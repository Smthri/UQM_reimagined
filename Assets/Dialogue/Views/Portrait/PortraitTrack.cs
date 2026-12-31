using UQM.AnimatedImages;
using UnityEngine;

namespace UQM.Dialogue
{
    // TransmissionArt owns the existing schedules, palette blends and speech
    // poses. The dialogue scene remains the only clock for this prefab variant.
    public sealed class PortraitTrack : ImageTrack
    {
        [SerializeField] TransmissionArt art;
        public float VoiceLevel { get; set; }

        public void Bind(DialogueSession session)
        {
            VoiceLevel = 0;
            art.Load(session.Book, session.Current?.Palette ?? 0, session.Profile.Ship);
        }

        public void Present(Speech line, bool psychic) => art.Present(line, psychic);

        public override void Advance(float seconds) => art.Tick(seconds, VoiceLevel);
    }
}
