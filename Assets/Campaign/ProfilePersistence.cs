using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UQM.Dialogue;
using UQM.Hyperspace;
using UQM.PlanetSurface;
using UQM.SolarSystem;
using UQM.Title;
using UnityEngine;

namespace UQM.Campaign
{
    // File slots, the persisted data and the checks at the save boundary.
    public sealed partial class PlayerProfile
    {
        [Serializable]
        sealed class SaveData
        {
            public int Version, CurrentStar;
            public string CaptainName;
            public FlightState Flight;
            public HyperFlight Transit;
            public SurfaceSave Surface;
            public EncounterSave Encounter;
            public SystemPatrolState Patrols;
            public HyperEncounters Encounters;
            public double FleetGrace;
            public bool ValidLocation => Flight.IsValid && Transit.Valid && Patrols?.IsValid != false &&
                Encounters?.Valid != false && FleetGrace is >= 0 and <= FleetGraceSeconds &&
                (!Transit.Active || (!Docked && CurrentStar == -1 && !Flight.Saved));
            public bool Docked;
            public Supplies Ship;
            public CaptainLog Log;
            public CampaignState Story;
            public List<WorldRecord> Worlds;
            public List<Visit> Visits;
        }

        const int Version = 5;
        public const int NameLimit = 15; // SIS_NAME_SIZE includes a terminator.
        static readonly string TestFolder = $"UQM-Play-{Guid.NewGuid():N}";
        // Windows Unity can return forward slashes. Normalize before comparing
        // slot paths to FileInfo.FullName, which uses the native separator.
        internal static string Root => Path.GetFullPath(Application.isBatchMode
            ? Path.Combine(Path.GetTempPath(), TestFolder) : Application.persistentDataPath);
        static string Folder => Path.Combine(Root, "Captains");
        public static string DefaultName => GameLanguage.Text("Zelnick", "Зельник");
        public static string DefaultPath => Slot(DefaultName);
        public static bool Exists => SavedGames().Length > 0;

        // Case-insensitive keys, independent of Windows filename rules and UI language.
        static string Slot(string captain, bool manual = false)
        {
            string key = BitConverter.ToString(Encoding.UTF8.GetBytes(captain.ToUpperInvariant())).Replace("-", "");
            return Path.Combine(Folder, key + (manual ? ".manual.json" : ".auto.json"));
        }

        public static bool HasCheckpoint(string captain) => File.Exists(Slot(captain));

        internal static FileInfo[] SavedGames()
        {
            var files = new List<FileInfo>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var file in new DirectoryInfo(Folder).EnumerateFiles("*.json"))
                        if (file.Name.EndsWith(".auto.json") || file.Name.EndsWith(".manual.json"))
                            files.Add(file);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Debug.LogWarning(e.Message);
            }
            files.Sort((a,b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            return files.ToArray();
        }

        internal static PlayerProfile ReadSlot(FileInfo file)
        {
            if (!File.Exists(file.FullName)) return null;
            var profile = Load(file.FullName);
            if (profile.unreadable) return null;
            string auto = Slot(profile.CaptainName);
            if (file.FullName != auto && file.FullName != Slot(profile.CaptainName, true))
                return null;
            profile.path = auto;
            return profile;
        }

        internal static bool TrySelect(FileInfo file)
        {
            var profile = ReadSlot(file);
            if (profile == null) return false;
            Current = profile;
            return true;
        }

        internal static bool BeginNew(string captain, bool replaceExisting)
        {
            captain = captain.Trim();
            if (!ValidName(captain) || (!replaceExisting && HasCheckpoint(captain))) return false;
            var profile = new PlayerProfile(Slot(captain));
            profile.data.CaptainName = captain;
            profile.CurrentStar = 82; // Sol
            if (!profile.Save()) return false;
            Current = profile;
            return true;
        }

        static bool ValidName(string name) => !string.IsNullOrWhiteSpace(name) &&
            name.Length <= NameLimit && name == name.Trim() && !Array.Exists(name.ToCharArray(), char.IsControl);

        string path;
        readonly SaveData data;
        bool unreadable;
        public string Error { get; private set; }

        static bool OnSurface(Vector2 point) => point.x >= 0 && point.x < Expedition.Width &&
            point.y >= 0 && point.y < Expedition.Height;

        public static PlayerProfile Load(string path)
        {
            if (!File.Exists(path)) return new PlayerProfile(path);
            try
            {
                var saved = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (saved?.Version != Version || !ValidName(saved.CaptainName) || saved.Ship?.IsValid != true ||
                    saved.Story?.Valid != true ||
                    !saved.ValidLocation ||
                    (saved.Ship.Upgrades & ~Supplies.AllUpgrades) != 0 ||
                    saved.Worlds == null || saved.Visits == null || saved.Worlds.Exists(w => w == null ||
                        string.IsNullOrWhiteSpace(w.Star) || string.IsNullOrWhiteSpace(w.World) ||
                        !OnSurface(w.Target) ||
                        w.Wrecks?.Exists(r => r == null || r.Index < 0 || !OnSurface(r.Position)) == true))
                    throw new InvalidDataException("Invalid or unsupported player profile");
                var profile = new PlayerProfile(path, saved);
                if (!profile.Clock.Valid)
                    throw new InvalidDataException("Invalid fleet orders in player profile");
                if (saved.Log == null || !saved.Log.Restore(profile.Clock.Days))
                    throw new InvalidDataException("Invalid captain's log");
                // Rebuild the inventory view only. Quest state and journal
                // entries were committed with each landing.
                foreach (var visit in saved.Visits)
                {
                    if (visit?.Gathered == null || visit.Gathered.Exists(i => i == null ||
                        string.IsNullOrWhiteSpace(i.Name) || i.Kind < 0 || i.Kind > 2 || i.Index < 0 ||
                        (i.Kind == 0 && (i.Category < 0 || i.Category > 7)) || i.Amount < 0 ||
                        i.ReportNumber is < 0 or > 32))
                        throw new InvalidDataException("Invalid landing record");
                    var record = saved.Worlds.Find(w => w.Matches(visit));
                    if (record == null) throw new InvalidDataException("Missing planet in landing log");
                    record.Include(visit, profile.Inventory);
                }
                if (saved.Encounter?.Present == true &&
                    (saved.Surface?.Present == true || !saved.Encounter.Restore(profile)))
                    throw new InvalidDataException("Invalid encounter");
                if (saved.Surface?.Present == true)
                {
                    var state = saved.Surface;
                    if (saved.Docked || saved.Transit.Active || state.Record < 0 || state.Record >= saved.Worlds.Count)
                        throw new InvalidDataException("Invalid surface location");
                    var record = saved.Worlds[state.Record];
                    var world = SurfaceSave.ResolveWorld(record, profile.CurrentStar);
                    if (world?.surface == null) throw new InvalidDataException("Missing survey world");
                    profile.pendingSurvey = profile.CreateSurvey(world, record);
                    if (!profile.pendingSurvey.Restore(state))
                        throw new InvalidDataException("Invalid lander data");
                }
                return profile;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
            {
                // A broken or newer save stays intact. An explicit fresh start
                // may replace it, but ordinary automatic saves must never do so.
                return new PlayerProfile(path) { Error = e.Message, unreadable = true };
            }
        }

        internal static event Action Autosaved;

        public bool Save() => Autosave(null);
        internal bool SaveEncounter(EncounterSave encounter) => Autosave(encounter);

        bool Autosave(EncounterSave encounter)
        {
            if (!Write(path, encounter:encounter)) return false;
            Autosaved?.Invoke();
            return true;
        }

        internal bool SaveManual() => Write(Slot(CaptainName, true));
        internal bool SaveManual(SurfaceSave survey) => Write(Slot(CaptainName, true), survey);

        internal bool SaveManual(EncounterSave encounter) => Write(Slot(CaptainName, true), encounter:encounter);

        bool Write(string path, SurfaceSave survey = null, EncounterSave encounter = null)
        {
            if (unreadable || pendingSurvey != null || PendingEncounter != null || (Deployed && survey == null)) return false;
            if (!Ship.IsValid || !data.ValidLocation || !Story.Valid || !Clock.Valid ||
                (Ship.Upgrades & ~Supplies.AllUpgrades) != 0 ||
                survey != null && (Docked || Transit.Active || !survey.Valid || survey.Active != Deployed ||
                    survey.Record < 0 || survey.Record >= Worlds.Count || Worlds[survey.Record].StarId != CurrentStar))
            {
                Error = "Invalid ship or flight data";
                return false;
            }
            try
            {
                // Attach the checkpoint to the file only. The live scene
                // already owns its active conversation or expedition.
                data.Surface = survey;
                data.Encounter = encounter;
                WriteFile(path, JsonUtility.ToJson(data, true));
                Error = null;
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Error = e.Message;
                return false;
            }
            finally { data.Surface = null; data.Encounter = null; }
        }

        internal static void WriteFile(string path, string json)
        {
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            try
            {
                File.WriteAllText(temp, json);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
