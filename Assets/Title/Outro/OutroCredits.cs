using System.Collections.Generic;
using UQM.Dialogue;
using UnityEngine;

namespace UQM.Title
{
    sealed class OutroCredits : TitlePanel
    {
        // credits.c plays these silent conversations while the names scroll.
        readonly string[] groups = {
            "zoqfotpik","talkingpet","orz","utwig","thraddash","supox","syreen","shofixti",
            "pkunk","yehat","druuge","urquan","vux","kohrah","arilou"
        };
        readonly List<DialogueSession> calls = new();
        readonly SetupText[] captions = new SetupText[3];
        protected override Texture2D Font => font;
        Texture2D font;
        RectTransform roll;
        SetupText speaker;
        PortraitTrack portrait;
        List<(float at,string text)> pages;
        int index, page;
        float elapsed, duration, distance, seconds;

        internal void Begin(DialogueScene scene, string script)
        {
            font = scene.type;
            BuildRoll(script);
            speaker = Label(transform,"",395,269,760);
            speaker.color = Amber;
            portrait = Instantiate(scene.portrait,transform,false);
            var frame = (RectTransform)portrait.transform;
            frame.anchoredPosition = new Vector2(395,55);
            frame.localScale = Vector3.one * .69f;
            for (int i=0; i<captions.Length; ++i)
            {
                captions[i] = Label(transform,"",395,-166-i*39,768);
                captions[i].color = Color.white;
            }

            // Only read the scripted lines. No Deliver, Complete or checkpoint
            // during the credits, even when the player advances an outtake.
            foreach (var group in groups)
            {
                var call = new DialogueSession(scene.Session.Profile,new(group,EncounterContext.Outtakes));
                calls.Add(call);
                foreach (var line in call.Lines) duration += line.Duration;
            }
            Bind();
        }

        void BuildRoll(string script)
        {
            roll = Rect(transform,"Credits",-403,-515,760,0);
            int y = 0, height = 30;
            bool columns = false;
            foreach (string row in script.Replace("\r","").Split('\n'))
            {
                if (row.Length == 0 || row.StartsWith("#")) continue;
                if (row is "13 C" or "13 R/146,L/165" or "17 C" or "45 C")
                {
                    columns = row.Contains(',');
                    height = row.StartsWith("45") ? 68 : row.StartsWith("17") ? 39 : 30;
                    continue;
                }
                if (row.Trim().Length != 0)
                {
                    var cells = row.Split('\t');
                    for (int i=0; i<cells.Length; ++i)
                    {
                        string value = cells[i].Trim();
                        if (value.Length == 0) continue;
                        if (value == "THE END") value = GameLanguage.Text(value,"КОНЕЦ");
                        int width = columns ? 363 : 756;
                        var label = Label(roll,value,columns ? i*382-191 : 0,-y,width);
                        label.rectTransform.sizeDelta = new Vector2(width,height);
                        label.color = height == 30 && value == value.ToUpperInvariant() || height == 68
                            ? Amber : Color.white;
                        distance = y+515;
                    }
                }
                y += height+12;
            }
        }

        void Bind()
        {
            var call = calls[index];
            speaker.Text = call.Book.DisplayName;
            portrait.Bind(call);
            portrait.VoiceLevel = .1f;
            Speak();
        }

        void Speak()
        {
            var line = calls[index].Current;
            portrait.Present(line,false);
            pages = line.Captions(768,32,captions.Length);
            page = -1;
        }

        internal bool Tick(float dt, bool advance)
        {
            if (index == calls.Count) return !advance && (seconds += dt) < 4;
            var call = calls[index];
            float end = call.Current.Duration;
            if (advance) dt = (page+1 < pages.Count ? pages[page+1].at : end) - seconds;
            seconds += dt;
            elapsed += dt;
            roll.anchoredPosition = new Vector2(-403,-515+distance*Mathf.Clamp01(elapsed/duration));
            if (seconds >= end)
            {
                seconds -= end;
                call.Advance();
                if (call.Current != null) Speak();
                else if (++index < calls.Count) Bind();
                else
                {
                    portrait.Present(null,false);
                    foreach (var label in captions) label.Text = "";
                    return true;
                }
            }
            while (page+1 < pages.Count && seconds >= pages[page+1].at)
            {
                var lines = pages[++page].text.Split('\n');
                for (int i=0; i<captions.Length; ++i) captions[i].Text = i < lines.Length ? lines[i] : "";
            }
            portrait.Advance(dt);
            return true;
        }
    }
}
