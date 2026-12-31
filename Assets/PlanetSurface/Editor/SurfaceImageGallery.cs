using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UQM.AnimatedImages;
using UQM.SolarSystem;
using UQM.Title;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UQM.PlanetSurface
{
    // Batch-only review sheet. Render instances of the exported variants at
    // their native rates, without saving a scene or touching any captain.
    public static class SurfaceImageGallery
    {
        enum Page { Overview, Minerals, Biology }

        public static void Record() =>
            RecordPage(Page.Overview, "Previews/Surface Animations", 1920, 1080, 60, 6*60);

        // Sixteen seconds gives a seamless repeat for all four mineral rates.
        public static void RecordMinerals() =>
            RecordPage(Page.Minerals, "Minerals/Previews/Minerals", 2560, 1728, 30, 16*30);

        // Thirteen four-pose cycles and four turns of the crawler beacon.
        public static void RecordBiology() =>
            RecordPage(Page.Biology, "Biology/Previews/Surface Biology", 1920, 1200, 60, 446);

        // Open with the flower facing forward, extended spines, spread wings
        // and other identifying features. These offsets only apply here.
        static int BiologyPose(int index) => index switch
        {
            0 or 18 => 3,
            2 or 6 or 13 or 19 or 20 => 2,
            3 or 11 or 15 or 16 or 17 or 22 => 1,
            24 => 4,
            _ => 0
        };

        static void RecordPage(Page page, string path, ushort W, ushort H, int rate, int frames)
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use batch mode");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = H/2;
            cam.aspect = W/(float)H;
            cam.transform.position = new Vector3(W/2, H/2, -100);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(8, 15, 32, 255);
            cam.allowHDR = false;
            var target = RenderTexture.GetTemporary(W, H, 24);
            var frame = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var previous = RenderTexture.active;
            try
            {
                cam.targetTexture = target;
                var canvas = new GameObject("Captions",typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.planeDistance = 1;
                canvas.worldCamera = cam;
                var tracks = Arrange(canvas.transform, W, H, page);
                var start = tracks.Select((track, i) => page == Page.Biology
                    ? BiologyPose(i) / (double)track.Sequence.FramesPerSecond : 0).ToArray();
                Canvas.ForceUpdateCanvases();
                var output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../planet_surface/animations", path));
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                using var movie = new MediaEncoder(output + ".mp4",
                    new VideoTrackAttributes { width=W, height=H, frameRate=new MediaRational(rate),
                        bitRateMode=VideoBitrateMode.High });
                for (int tick = -3; tick < frames; tick++)
                {
                    // Restart the one-shots for review. Catch the first bright
                    // lightning stroke in the still taken one second in.
                    for (int i = 0; i < tracks.Count; ++i)
                    {
                        var track = tracks[i];
                        int time = track.Sequence.Loop ? tick : track.Sequence.name == "Lightning"
                            ? (tick+2) % (rate/2) : tick % (2*rate);
                        track.Seek(start[i] + Math.Max(time, 0) / (double)rate);
                    }
                    cam.Render();
                    if (tick < 0) continue;
                    RenderTexture.active = target;
                    frame.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
                    if (tick == (page == Page.Biology ? 0 : rate))
                        File.WriteAllBytes(output + ".png", frame.EncodeToPNG());
                    if (!movie.AddFrame(frame)) throw new IOException("Unable to record frame " + tick);
                }
                Debug.Log($"SURFACE GALLERY OK - {tracks.Count} prefabs, {frames} video frames");
            }
            finally
            {
                RenderTexture.active = previous;
                cam.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(frame);
            }
        }

        static List<SpriteTrack> Arrange(Transform canvas, int W, int H, Page page)
        {
            var font = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Title/Art/Setup Type.png");
            var tracks = new List<SpriteTrack>();
            var ink = new Color32(194, 218, 246, 255);
            RectTransform Place(string name, float x, float y, float w, float h)
            {
                var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
                rect.SetParent(canvas, false);
                rect.anchoredPosition = new Vector2(x - W/2, H/2 - y);
                rect.sizeDelta = new Vector2(w,h);
                return rect;
            }
            void Label(string text, int x, int y, int w, int h, Color color, bool left = false)
            {
                var label = Place(text,x,y,w,h).gameObject.AddComponent<SetupText>();
                label.atlas = font;
                label.color = color;
                label.Text = text;
                label.left = left;
            }
            void Group(string title, int x, int y, int width, Color color)
            {
                Place(title, x+width/2, y, width, 2).gameObject.AddComponent<Image>().color = color;
                Label(title, x+width/2, y+23, width, 20, color, true);
            }
            void Show(SpriteTrack prefab, string caption, int x, int y, int size, int width, int offset, int height = 17)
            {
                var track = Object.Instantiate(prefab);
                track.transform.position = new Vector3(x, H-y, 0);
                track.transform.localScale = Vector3.one * (size / track.Sequence[0].bounds.size.x);
                tracks.Add(track);
                var lines = SetupText.Wrap(caption, width, height);
                for (int j = 0; j < lines.Count; j++)
                    Label(lines[j], x, y+offset+j*(height+2), width, height, ink);
            }
            if (page == Page.Biology)
            {
                var library = AssetDatabase.LoadAssetAtPath<SurfaceImages>(BuildSurfaceImages.Folder + "/Surface Images.asset");
                var mint = new Color32(111,237,182,255);
                Label("SURFACE BIOLOGY",552,46,1000,40,Color.white,true);
                Label("PLANET SURFACE    /    26 LIFE FORMS",1634,46,468,22,mint);
                Place("Header",960,87,1816,3).gameObject.AddComponent<Image>().color = mint;
                for (int row = 1; row < 4; row++)
                    Place("Row",960,87+274*row,1816,2).gameObject.AddComponent<Image>().color = new Color32(33,62,92,255);
                for (int i = 0; i < 28; i++)
                {
                    var prefab = i switch
                    {
                        26 => library.Wreck,
                        27 => library.Sample,
                        _ => library.Contact(new Site(new SurfaceNode { type = i }, 2, 0))
                    };
                    if (!prefab || (i < 26 && !prefab.name.StartsWith($"{i:00} ", StringComparison.Ordinal)))
                        throw new InvalidDataException("Check biology binding for " + i);
                    string name = i < 26 ? prefab.name.Substring(3) : i == 27 ? "Stasis pod" : prefab.name;
                    int size = i is 24 or 26 ? 224 : i == 27 ? 200 : 240;
                    Show(prefab, name, 180+(i%7)*260, 208+(i/7)*274, size, 244, 123, 22);
                }
                return tracks;
            }
            if (page == Page.Minerals)
            {
                var library = AssetDatabase.LoadAssetAtPath<SurfaceImages>(BuildSurfaceImages.Folder + "/Surface Images.asset");
                var index = Path.Combine(Application.dataPath, "../../planet_surface/animations/Minerals/index.tsv");
                var entries = File.ReadLines(index).Skip(1).Select(line => line.Split('\t')).ToLookup(row => row[1]);
                var ids = new HashSet<int>();
                void Section(string key, string title, int category, int x, int y, int width, int columns)
                {
                    Group($"{title}   /   {Minerals.Price(category)} RU PER UNIT", x, y, width,
                        MapOverlay.MineralColor(category));
                    var rows = entries[key].ToArray();
                    int pitch = width / columns;
                    for (int i = 0; i < rows.Length; i++)
                    {
                        int id = int.Parse(rows[i][0]);
                        string name = rows[i][2];
                        var prefab = library.Contact(new Site(new SurfaceNode { type = id }, 0, 0));
                        if (!ids.Add(id) || !prefab || prefab.name != $"{id:000} {name}")
                            throw new InvalidDataException("Check mineral binding for " + name);
                        int row = i / columns, count = Math.Min(columns, rows.Length - row * columns);
                        int center = x + width/2 + ((i % columns)*2 + 1 - count)*pitch/2;
                        Show(prefab, name, center, y + 92 + row*144, 96, pitch-8, 56);
                    }
                }
                Label("MINERAL FIELD GUIDE", 548, 44, 1000, 34, Color.white, true);
                Section("COMMON", "COMMON", 0, 48, 84, 2116, 13);
                Section("CORROSIVE", "CORROSIVE", 1, 2196, 84, 316, 2);
                Section("BASE_METAL", "BASE METALS", 2, 48, 580, 2464, 15);
                Section("RARE_EARTH", "RARE EARTHS", 4, 48, 1076, 2464, 15);
                Section("NOBLE", "NOBLE GASES", 3, 48, 1284, 800, 5);
                Section("EXOTIC", "EXOTIC", 7, 880, 1284, 1632, 10);
                Section("PRECIOUS", "PRECIOUS", 5, 48, 1492, 760, 5);
                Section("RADIOACTIVE", "RADIOACTIVE", 6, 840, 1492, 1672, 11);
                if (ids.Count != BuildSurfaceImages.MineralCount) throw new InvalidDataException("Incomplete mineral guide");
                Label($"{ids.Count} MINERALS   /   {tracks.Sum(t=>t.Sequence.Count)} FRAMES", 2322, 44, 380, 20, ink);
                return tracks;
            }
            var landmarks = StarHeader.Catalog()
                .SelectMany(star => StarSystem.Read(star.asset).planets)
                .SelectMany(planet => planet.moons.Prepend(planet))
                .SelectMany(world => world.surface?.energy ?? Array.Empty<SurfaceNode>())
                .GroupBy(site => site.model ?? "ruins")
                .ToDictionary(group => group.Key, group => group.First().name);
            void Row(string group, int x, int y, int spacing, int size)
            {
                int index = 0;
                // Only review the world variant for each source, even if the
                // artist has also created UI or customized variants beside it.
                var paths = Directory.GetFiles(BuildSurfaceImages.Folder + "/" + group,
                    "*.flipbook", SearchOption.AllDirectories);
                // The overview shows one example in each scanner color.
                IEnumerable<string> examples = group == "Minerals"
                    ? new[] { 5,15,28,17,60,78,91,129 }.Select(id =>
                        paths.Single(p => Path.GetFileName(p).StartsWith($"{id:000} ", StringComparison.Ordinal)))
                    : paths.OrderBy(p => Path.GetFileName(p) == "Explored base.flipbook"
                        ? "moonbase~" : Path.GetFileName(p), StringComparer.Ordinal);
                foreach (string path in examples)
                {
                    string variant = Path.ChangeExtension(path, "prefab").Replace('\\','/');
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant);
                    if (!prefab) throw new FileNotFoundException("Missing world image", variant);
                    string name = prefab.name;
                    if (char.IsDigit(name[0])) name = name.Substring(name.IndexOf(' ')+1);
                    if (landmarks.TryGetValue(name, out string caption)) name = caption;
                    Show(prefab.GetComponent<SpriteTrack>(), name, x + (index%14)*spacing, y + (index/14)*201,
                        size, Math.Min(124, spacing-8), 82);
                    index++;
                }
            }
            Label("PLANET SURFACE", 488, 48, 900, 34, Color.white, true);
            Group($"MINERALS   /   8 OF {BuildSurfaceImages.MineralCount}", 38, 96, 1028, new Color32(255,183,94,255));
            Group("HAZARDS", 1100, 96, 782, new Color32(253,118,102,255));
            Row("Minerals",102,208,132,144);
            Row("Hazards",1230,208,262,160);
            Group("ENERGY SITES",38,342,1844,new Color32(90,212,255,255));
            Row("Energy",102,448,132,130);
            Group("BIOLOGY",38,590,1844,new Color32(102,234,177,255));
            Row("Biology",102,698,132,132);
            Label($"{tracks.Count} SHOWN   /   {tracks.Sum(t=>t.Sequence.Count)} FRAMES", 1728, 48, 360, 20, ink);
            return tracks;
        }
    }
}
