using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UQM.PlanetSurface;
using UnityEngine;

namespace UQM.Campaign
{
    [Serializable]
    public sealed class LogEntry
    {
        [SerializeField] string id, trigger, reading;
        [SerializeField] int day;
        [SerializeField] bool read;
        internal LogEntry(string id, string trigger, int day, string reading) =>
            (this.id, this.trigger, this.day, this.reading) = (id, trigger, day, reading);

        public string Id => id;
        public string Trigger => trigger;
        public int Day => day;
        public bool Read => read;
        public string Source => LogCatalog.Source(trigger);
        public string Quest => LogCatalog.Find(id).quest;
        public string Text => LogCatalog.Find(id).Localized;
        public string Kind => LogCatalog.Find(id).kind;
        public string Coordinates => string.IsNullOrEmpty(reading) ? LogCatalog.Find(id).coordinates : reading;
        internal string Reading => reading ?? "";
        internal void MarkRead() => read = true;
    }

    // Derived only from what this captain has heard or observed. In particular,
    // two people disagreeing about a location is not a quest state transition.
    public sealed class QuestNotes
    {
        readonly List<LogEntry> notes = new();
        public string Id { get; }
        public string Title => LogCatalog.Title(Id);
        public IReadOnlyList<LogEntry> Notes => notes;
        public string Outcome { get; private set; }
        public bool Closed => Outcome != null;
        public bool Unread => notes.Exists(n => !n.Read);
        internal int Latest { get; private set; }
        internal QuestNotes(string id) => Id = id;

        internal void Include(LogEntry entry, int order)
        {
            notes.Add(entry);
            Latest = order;
            if (entry.Kind is "done" or "lost") Outcome = entry.Kind;
        }
    }

    [Serializable]
    public sealed class CaptainLog
    {
        [SerializeField] List<LogEntry> entries = new();
        [SerializeField] string pinned;
        const string ProbePosition = "probe/THIS_IS_PROBE_42";
        readonly HashSet<(string id, string reading)> known = new();
        readonly Dictionary<string, QuestNotes> groups = new();

        public IReadOnlyList<LogEntry> Entries => entries;
        public bool Has(string id) => entries.Exists(e => e.Id == id);
        public QuestNotes Find(string id) => id != null && groups.TryGetValue(id, out var quest) ? quest : null;
        public QuestNotes Pinned => Find(pinned);
        public int Unread { get; private set; }

        public List<QuestNotes> Quests()
        {
            var result = new List<QuestNotes>(groups.Values);
            result.Sort((a, b) => b.Latest.CompareTo(a.Latest));
            if (Pinned != null)
            {
                result.Remove(Pinned);
                result.Insert(0, Pinned);
            }
            return result;
        }

        public void Pin(string quest)
        {
            if (quest == null) pinned = null;
            else if (Find(quest) is { Closed: false }) pinned = quest;
        }

        public void Read(LogEntry entry)
        {
            if (entry == null || entry.Read || !entries.Contains(entry)) return;
            entry.MarkRead();
            --Unread;
        }

        void Index(LogEntry entry, int order)
        {
            if (!groups.TryGetValue(entry.Quest, out var quest))
                groups.Add(entry.Quest, quest = new QuestNotes(entry.Quest));
            quest.Include(entry, order);
            if (quest.Closed && pinned == quest.Id) pinned = null;
            if (!entry.Read) ++Unread;
        }

        internal bool Restore(int today)
        {
            if (entries == null) return false;
            for (int i = 0; i < entries.Count; ++i)
            {
                var entry = entries[i];
                var note = LogCatalog.Find(entry?.Id);
                if (note == null || Array.IndexOf(note.on, entry.Trigger) < 0 ||
                    entry.Day < 0 || entry.Day > today || !known.Add((entry.Id,entry.Reading))) return false;
                if (entry.Reading.Length > 0 && (entry.Trigger != ProbePosition ||
                    !Regex.IsMatch(entry.Reading, @"\A[+-][0-9]{3}\.[0-9] : [+-][0-9]{3}\.[0-9]\z"))) return false;
                Index(entry, i);
            }
            return string.IsNullOrEmpty(pinned) || Pinned != null;
        }

        internal int Record(string trigger, int day, Vector2Int? reportedTenths = null)
        {
            var changes = LogCatalog.For(trigger);
            if (changes == null) return 0;
            // slyland.c splices two signed numbers just before THIS_IS_PROBE_42.
            // Keep the pair in transmission order, without solving for its origin.
            string reading = "";
            if (trigger == ProbePosition && reportedTenths is Vector2Int pair)
            {
                if (pair.x is < -9999 or > 9999 || pair.y is < -9999 or > 9999) return 0;
                reading = FormattableString.Invariant($"{pair.x/10m:+000.0;-000.0;+000.0} : {pair.y/10m:+000.0;-000.0;+000.0}");
            }
            int before = entries.Count;
            foreach (var note in changes)
            {
                if (!known.Add((note.id,reading))) continue;
                var entry = new LogEntry(note.id, trigger, day, reading);
                Index(entry, entries.Count);
                entries.Add(entry);
            }
            return entries.Count - before;
        }

        internal void Survey(WorldRecord world, int day)
        {
            if (Record($"orbit/{world.StarId}.{world.PlanetIndex}.{world.MoonIndex}", day) == 0) return;
            var rainbow = Find("rainbow");
            if (rainbow == null || Has("rainbow.all")) return;
            int surveyed = 0;
            foreach (var note in rainbow.Notes)
                if (note.Trigger.StartsWith("orbit/", StringComparison.Ordinal)) ++surveyed;
            if (surveyed == 10) Record("mission/rainbows", day);
        }

        // Called after WorldRecord.Include.
        // Ruins reveal their reports in encounter order, not map node order.
        internal void Landing(WorldRecord world, Visit visit, int day)
        {
            if (world.ClearedEvilOnes) Record("cargo/evil-ones", day);
            foreach (var item in visit.Gathered)
            {
                if (item.Kind == 1 && !string.IsNullOrWhiteSpace(item.Report))
                {
                    int ordinal = item.ReportNumber > 0 ? item.ReportNumber :
                        1 + world.Reports.FindIndex(r => r.Report == item.Report);
                    string address = $"{world.StarId}.{world.PlanetIndex}.{world.MoonIndex}.{ordinal}";
                    Record("report/" + address, day);
                    if (!visit.Lost && item.Amount > 0) Record("cargo/" + address, day);
                }
                if (visit.Lost || item.Amount <= 0) continue;
                if (item.Kind == 0 && item.Category == 6) Record("cargo/radioactives", day);
                if (item.Kind != 2 || world.PlanetIndex != 0 || world.MoonIndex != -1) continue;
                if (world.StarId == 496 && item.Type == 25) Record("cargo/beast", day);
            }
        }
    }
}
