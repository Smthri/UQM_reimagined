using System;
using UQM.PlanetSurface;
using UnityEngine;
using UnityEngine.UI;

namespace UQM.Dialogue
{
    // A single draw call for the Blender background and its expression cels.
    // A track's clock advances in seconds, independent of the display refresh.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TransmissionArt : MaskableGraphic
    {
        const int Circular = 1, Yoyo = 2, RandomFrame = 4, WaitTalking = 8, Palette = 16, Disabled = 64;
#pragma warning disable CS0649 // Imported from .ani and LOCDATA via JsonUtility.
        [Serializable] sealed class Tile { public int x, y, w, h, u, v; }
        [Serializable] sealed class Layout { public int scale, colors; public Tile[] frames; }
        [Serializable] sealed class Track
        {
            public int start, count, flags, mask;
            public float rate, jitter, restart, variance;
            public bool Has(int flag) => (flags & flag) != 0;
            public float Delay(System.Random random, bool idle) => Mathf.Max(1f/60,
                (idle ? restart : rate) + (float)random.NextDouble() * (idle ? variance : jitter));
        }
        [Serializable] sealed class Schedule { public Track[] ambient; public Track transition, talk; }
#pragma warning restore CS0649

        struct Position
        {
            public int frame, step;
            public float delay;

            public float Advance(Track track, System.Random random)
            {
                // Circular sequences end on the last image. Ping-pong and
                // randomized sequences return to their first (neutral) image.
                int n = track.count;
                if (track.Has(Yoyo))
                {
                    step = (step + 1) % (2 * (n - 1));
                    frame = Math.Min(step, 2 * (n - 1) - step);
                }
                else
                {
                    step = (step + 1) % n;
                    frame = track.Has(RandomFrame) ? step == 0 ? 0 : random.Next(n)
                        : step == 0 ? n - 1 : step - 1;
                }
                float duration = track.Delay(random, step == 0);
                delay += duration;
                return duration;
            }
        }

        readonly System.Random random = new();
        Layout layout;
        Schedule tracks;
        Texture2D[] sheets;
        Position[] states;
        int active, colorIndex, baseColor, mouth, transition, actor;
        float talkDelay, turnDelay, effect;
        bool zoqFotPik, hayes, speaking, translator, yehat, chmmr, slylandro, holdSpeechPose;
        // commanim.c lets each WAIT_TALKING gesture return to neutral
        // before the speech crop appears. The Yehat consoles keep running.
        int speechBlockers;
        // SelectAlienPIK also pauses the smoke track. Fot's blink must
        // finish before either speaker can turn the eye away from center.
        bool PikSpeaking => zoqFotPik && actor == 2;
        int SpeechBlockers => PikSpeaking ? speechBlockers | (1 << 1) : speechBlockers;
        // Zero is neutral. Fot turns toward Zoq on the positive side and
        // toward Pik on the negative side, reversing the old turn first.
        int TurnTarget => !speaking ? 0 : PikSpeaking ? -tracks.transition.count : tracks.transition.count;
        bool CanTalk => speaking && transition == TurnTarget && (active & SpeechBlockers) == 0;
        float jawLevel, jawInterval;
        Material lighting;
        int litIndex;
        float power, fadeDuration, fadeOutDuration;
        internal float NormalLighting => hayes ? Mathf.SmoothStep(0, 1, power) : power;
        public override Texture mainTexture => sheets == null ? Texture2D.whiteTexture : sheets[colorIndex];

        StarbaseDock dock;

        public void Load(DialogueBook book, int palette, Supplies ship)
        {
            raycastTarget = false;
            if (dock)
            {
                dock.gameObject.SetActive(false);
                Destroy(dock.gameObject);
                dock = null;
            }
            if (lighting) Destroy(lighting);
            lighting = null;
            material = Resources.Load<Material>("DialogueArt/Receiver");
            active = mouth = actor = 0;
            transition = 0;
            effect = talkDelay = turnDelay = 0;
            speaking = false;
            T Read<T>(string file) => JsonUtility.FromJson<T>(Resources.Load<TextAsset>("DialogueArt/" + file).text);
            layout = Read<Layout>(book.portrait + "_tiles");
            tracks = Read<Schedule>(book.name);
            // Yehat insignia belongs to the crew for the entire encounter,
            // including replays. Both scripts use palette zero for speech.
            yehat = book.portrait == "yehat";
            int firstSheet = book.name == "yehatrebels" ? 1 : 0;
            sheets = new Texture2D[yehat ? 1 : layout.colors];
            for (int i = 0; i < sheets.Length; ++i)
                sheets[i] = Resources.Load<Texture2D>($"DialogueArt/{book.portrait}_{firstSheet + i}");
            zoqFotPik = book.name == "zoqfotpik";
            hayes = book.portrait == "commander";
            translator = book.portrait is "urquan" or "kohrah";
            chmmr = book.name == "chmmr";
            slylandro = book.name == "slylandro";
            holdSpeechPose = hayes || zoqFotPik || translator || chmmr ||
                book.name is "arilou" or "druuge" or "melnorme" or "mycon" or "shofixti" or "supox" or
                    "syreen" or "talkingpet" or "thraddash" or "umgah" or "utwig" or "vux";
            speechBlockers = 0;
            // commglue.c selects the starbase conversation only on the next
            // call after the alliance. Restoring power keeps the berth empty.
            if (book.name == "starbase")
            {
                // Replace starbas.c's arc welders and fixed flagship (40–95).
                tracks.ambient = Array.FindAll(tracks.ambient, track => track.start < 40);
            }
            jawInterval = book.portrait == "ilwrath" ? .105f : 0;
            states = new Position[tracks.ambient.Length];
            for (int i = 0; i < states.Length; i++)
            {
                var track = tracks.ambient[i];
                if ((yehat || holdSpeechPose || book.portrait == "pkunk") && track.Has(WaitTalking))
                    speechBlockers |= 1 << i;
                states[i].delay = track.Delay(random, true);
                if (track.Has(Circular)) states[i].frame = track.count - 1;
            }
            colorIndex = baseColor = Mathf.Clamp(palette, 0, sheets.Length - 1);
            // The Spathi start behind a black screen. ZEX loses his video
            // feed in the opposite direction on FOOL_AIEE1 (vuxc.c).
            litIndex = slylandro ? colorIndex : book.name == "safeones" ? 1 : 0;
            fadeDuration = book.name switch { "commander" => .6f, "orz" or "syreen" => .5f, "safeones" or "vux" => .25f, _ => 0 };
            // syreenc.c dims the room for a second and restores it in half a second.
            fadeOutDuration = book.name == "syreen" ? 1 : fadeDuration;
            power = baseColor == litIndex ? 1 : 0;
            if (fadeDuration > 0 || slylandro)
            {
                lighting = new Material(material);
                lighting.SetTexture("_LitAtlas", sheets[litIndex]);
                material = lighting;
            }
            // Camera.Render can synchronously rebuild all UI meshes. Finish
            // initializing the portrait's tracks before rendering the hull.
            if (book.name == "starbase") dock = StarbaseDock.Create(rectTransform, ship, material);
            SetAllDirty();
        }

        protected override void OnDestroy()
        {
            if (lighting) Destroy(lighting);
            base.OnDestroy();
        }

        public void Present(Speech line, bool psychic)
        {
            speaking = line != null && line.Animated;
            if (line != null)
            {
                actor = line.Actor;
                baseColor = line.Palette;
            }
            mouth = 0;
            jawLevel = 0;
            talkDelay = 0;
            turnDelay = zoqFotPik ? tracks.transition.rate : 0;
            effect = psychic ? 2.2f : 0;
            SetVerticesDirty();
        }

        public void Tick(float dt, float strength)
        {
            if (tracks == null || dt <= 0) return;
            bool dirty = false;
            int palette = slylandro ? colorIndex : baseColor;
            for (int i = 0; i < states.Length; i++)
            {
                Track track = tracks.ambient[i];
                if (track.count <= 1 || track.Has(Disabled) || (track.Has(Palette) && hayes && (baseColor == 0 || power > 0)))
                    continue;
                ref Position p = ref states[i];
                bool wait = (speaking || transition != 0) &&
                    (track.Has(WaitTalking) || (SpeechBlockers & (1 << i)) != 0);
                if ((yehat || holdSpeechPose) && wait && p.step == 0) continue;
                p.delay -= dt;
                while (p.delay <= 0)
                {
                    if (p.step == 0 && (wait || (active & track.mask) != 0))
                    {
                        p.delay += track.Delay(random, true);
                        continue;
                    }
                    float duration = p.Advance(track, random);
                    if (slylandro && track.Has(Palette))
                    {
                        // ProcessColormapAnims in commanim.c fades to the new
                        // table over the exact interval just drawn for its alarm.
                        // Complete each prior fade even if one tick spans several.
                        palette = litIndex;
                        litIndex = track.start + p.frame;
                        fadeDuration = duration;
                        lighting.SetTexture("_LitAtlas", sheets[litIndex]);
                    }
                    if (p.step != 0) active |= 1 << i;
                    else active &= ~(1 << i);
                    dirty |= !track.Has(Palette);
                }
                if (track.Has(Palette))
                {
                    if (slylandro) lighting.SetFloat("_LightBlend", palette == litIndex ? 0 : 1 - p.delay / fadeDuration);
                    else palette = track.start + p.frame;
                }
            }
            // Both sheets use the same UVs, so the clocks keep running as
            // spahome.c reveals the council or the other bridges change color.
            float targetPower = baseColor == litIndex ? 1 : 0;
            if (lighting && !slylandro && power != targetPower)
            {
                power = Mathf.MoveTowards(power, targetPower, dt / (targetPower == 0 ? fadeOutDuration : fadeDuration));
                if (power < 1 && colorIndex != litIndex) palette = colorIndex;
                lighting.SetFloat("_LightBlend", power == 1 ? 0 : NormalLighting);
            }
            if (dock) dock.Tick(dt);
            // One long pulse instead of the original rapid mind-control flashes.
            if (effect > 0)
            {
                effect = Mathf.Max(0, effect - dt);
                if (effect > .48f && effect < 1.45f) palette = 1;
            }
            if (palette != colorIndex)
            {
                colorIndex = Mathf.Clamp(palette, 0, sheets.Length - 1);
                SetMaterialDirty();
            }
            var turn = tracks.transition;
            int target = TurnTarget;
            if (transition != target && (active & SpeechBlockers) == 0)
            {
                turnDelay -= dt;
                while (transition != target && turnDelay <= 0)
                {
                    transition += Math.Sign(target - transition);
                    // Each direction already includes a neutral tile (023 or 026).
                    if (transition == 0 && target != 0) transition = Math.Sign(target);
                    if (transition == target) talkDelay = dt + turnDelay;
                    turnDelay += turn.Delay(random, false);
                    dirty = true;
                }
            }
            int count = PikSpeaking ? 2 : tracks.talk.count;
            if (jawInterval > 0)
            {
                // The recording supplies 512-sample peaks. Smooth them over
                // several frames so consonants don't chatter between poses.
                float opening = Mathf.InverseLerp(.05f, .85f, strength);
                jawLevel = Mathf.Lerp(jawLevel, opening, 1 - Mathf.Exp(-dt / .05f));
            }
            bool talking = CanTalk && count > 1;
            if (talking) talkDelay -= dt;
            while (talking && talkDelay <= 0)
            {
                int next;
                if (jawInterval > 0)
                {
                    // Follow the measured opening one hinge angle at a time.
                    // Hold a vowel in place until the sound actually changes.
                    float delta = jawLevel * (count - 1) - mouth;
                    next = Mathf.Abs(delta) > .65f ? mouth + Math.Sign(delta) : mouth;
                    if (next == mouth) { talkDelay = 0; break; }
                    talkDelay += jawInterval;
                }
                else
                {
                    next = mouth != 0 || strength < .012f ? 0 : random.Next(1, count);
                    // AdvanceTalkingSequence in commanim.c holds each open
                    // pose for rate + restart, then rests for rate.
                    talkDelay += holdSpeechPose ? tracks.talk.Delay(random,false) + (next == 0 ? 0 : tracks.talk.Delay(random,true))
                        : tracks.talk.Delay(random, next == 0);
                }
                dirty |= next != mouth;
                mouth = next;
            }
            if (dirty) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (layout == null) return;
            var bounds = rectTransform.rect;
            float sx = bounds.width / layout.frames[0].w, sy = bounds.height / layout.frames[0].h;
            float u = (float)layout.scale / mainTexture.width, v = (float)layout.scale / mainTexture.height;
            void Draw(int index)
            {
                Tile tile = layout.frames[index];
                float left = bounds.xMin + tile.x * sx, right = bounds.xMin + (tile.x + tile.w) * sx;
                float top = bounds.yMax - tile.y * sy, bottom = bounds.yMax - (tile.y + tile.h) * sy;
                float l = tile.u * u, r = (tile.u + tile.w) * u, t = 1 - tile.v * v, b = 1 - (tile.v + tile.h) * v;
                int k = vh.currentVertCount;
                vh.AddVert(new Vector3(left, bottom), color, new Vector2(l, b));
                vh.AddVert(new Vector3(left, top), color, new Vector2(l, t));
                vh.AddVert(new Vector3(right, top), color, new Vector2(r, t));
                vh.AddVert(new Vector3(right, bottom), color, new Vector2(r, b));
                vh.AddTriangle(k, k + 1, k + 2);
                vh.AddTriangle(k, k + 2, k + 3);
            }
            Draw(0);
            // UQM draws static tiles first and the remaining layers in reverse.
            for (int pass = 0; pass < 2; ++pass)
                for (int i = states.Length - 1; i >= 0; i--)
                {
                    var track = tracks.ambient[i];
                    if (track.Has(Disabled | Palette) || (track.count <= 1) != (pass == 0)) continue;
                    if (states[i].step == 0 && (track.mask & active) != 0) continue;
                    int id = track.start + states[i].frame;
                    // Chmmr 073 stamps one pixel and leaves the lift in place.
                    // Its full render holds 072. On the return trip hold 074.
                    Draw(chmmr && id == 73 && states[i].step > states[i].frame ? 74 : id);
                }
            // Translator tile 002 doubles as the open display and the
            // resting mouth. Each spoken pose fills that entire display.
            if (transition > 0 && !(translator && CanTalk)) Draw(tracks.transition.start + transition - 1);
            if (transition < 0) Draw(26 + (-transition - 1));
            if (CanTalk && tracks.talk.count > 0)
                Draw((PikSpeaking ? 29 : tracks.talk.start) + mouth);
        }
    }
}
