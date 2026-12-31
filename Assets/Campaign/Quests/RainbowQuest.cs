// Adapted from The Ur-Quan Masters 0.7.0 (GPL-2.0-or-later).
using UQM.PlanetSurface;

namespace UQM.Campaign
{
    public sealed class RainbowQuest : Quest
    {
        internal RainbowQuest(QuestBook book) : base(book,"rainbow") { }

        public int SurveyMask => Story["RAINBOW_WORLD0"] | Story["RAINBOW_WORLD1"] << 8;
        public override bool CheckStarted() => SurveyMask != 0;
        public override bool CheckCompleted() => SurveyMask == 1023;

        protected internal override void OnSurvey(WorldRecord world)
        {
            if (world.PlanetIndex != 0 || world.MoonIndex != -1) return;
            int i = world.StarId switch {
                62 => 0, 187 => 1, 274 => 2, 364 => 3, 381 => 4,
                400 => 5, 418 => 6, 440 => 7, 445 => 8, 462 => 9, _ => -1
            };
            if (i >= 0) Story[i < 8 ? "RAINBOW_WORLD0" : "RAINBOW_WORLD1"] |= 1 << (i % 8);
        }
    }
}
