using UQM.Title;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace UQM.Melee
{
    // Set by the additive scene loader before Start. A stand-alone match
    // never acquires this object or changes the captain's escort roster.
    internal sealed class EscortDuel
    {
        public int Player, Enemy, Crew, Opponents, SalvageRU;
        public bool Closed, Withdrawn;
        public bool CanWithdraw;
        public PlanetSurface.Supplies Loadout;
        public Fortress Target;
        public (SolarSystem.World world, bool shielded)? Planet;
        public MeleeSave Saved;
    }

    public sealed class MeleeBattle : MonoBehaviour
    {
        public Texture2D type, roster;
        public Arena Match { get; private set; }
        internal EscortDuel Duel { get; set; }
        Camera battlefield;
        Vector2Int windowSize;
        SpaceView view;
        BattleHud hud;
        MeleeAudio sound;
        string[] bindings;
        GameplayClock clock;
        float arrival=SpaceView.ArrivalDuration, aftermath;
        bool fire, special, reverse, leaving, resultShown;

        void Start()
        {
            battlefield=Camera.main;
            Layout();
            var saved = Duel == null ? MeleeSave.Take() : Duel.Saved;
            if (saved != null)
            {
                Match = new Arena(saved,Duel);
                arrival = saved.Ready;
                aftermath = saved.Aftermath;
                clock = saved.Clock;
                if (Duel != null) Duel.Saved = null;
                Match.SetAspect(battlefield.aspect);
            }
            else
            {
                int seed = UnityEngine.Random.Range(0,int.MaxValue);
                if (Duel == null)
                    Match = new Arena(seed,Fleet.Player,Fleet.Opponent,battlefield.aspect,
                        Fleet.Loadout(false),opponentFlagship:Fleet.Loadout(true));
                else
                {
                    Match = new Arena(seed,Duel.Player,Duel.Enemy,battlefield.aspect,Duel.Loadout,Duel.Target,
                        inEncounter:true,orbit:Duel.Planet);
                    Match.player.crew = Duel.Crew;
                    Match.enemy.crew = Duel.Opponents;
                }
            }
            sound=gameObject.AddComponent<MeleeAudio>();
            ApplySettings(TitleSettings.Current);
            if (Duel != null) Mix(0);
            view=new SpaceView(Match,battlefield,transform);
            view.Draw(clock.Alpha,0,arrivalSeconds:arrival);
            Match.SignalRaised=OnCue;
            hud=new BattleHud(this);
            hud.Refresh();
            if (Match.Finished) AdvanceResult(0);
        }

        void Layout()
        {
            var size=new Vector2Int(Screen.width,Screen.height);
            if (windowSize==size || size.x<=0 || size.y<=0) return;
            windowSize=size;
            battlefield.rect=BattleHud.Viewport(size.x,size.y);
            battlefield.aspect=battlefield.rect.width*size.x/size.y;
        }

        public void ApplySettings(TitleSettings settings)
        {
            bindings=settings.combat;
            sound.Apply(settings);
            settings.ApplyGraphics(battlefield,FindAnyObjectByType<Volume>());
        }

        void OnCue(Cue cue)
        {
            switch (cue.kind)
            {
                case Signal.Primary: sound.Primary(cue.value); break;
                case Signal.Secondary: sound.Secondary(cue.value); break;
                case Signal.Extra:
                    if (cue.value<0) sound.Pickup();
                    else sound.Ship(cue.value/100,cue.value%100);
                    break;
                case Signal.Blast: sound.Explode(); view.Effect(cue); break;
                case Signal.Impact: sound.Impact(cue.value); view.Effect(cue); break;
                default: view.Effect(cue); break;
            }
        }

        internal MeleeSave Capture() => Match.Capture(clock,arrival,aftermath);
        internal bool SaveGame() => Duel == null && Capture().Write();
        internal string Tip => Match.Target == null ? BattleHud.Tip(Match.player) :
            GameLanguage.Text("Destroy the generators, then fly the flagship through the lower gate.",
                "Уничтожьте генераторы и проведите флагман через нижние ворота.");

        public void Restart() => Leave("Melee");
        internal void Mix(float gain)
        {
            if (sound) sound.Mix(gain);
        }

        internal void ReturnToFleet()
        {
            if (Duel == null || leaving || (!Match.Finished && !Duel.CanWithdraw && Duel.Target == null)) return;
            leaving = true;
            Duel.Crew = Mathf.Clamp(Match.player.crew, 0, Match.player.Stats.MaxCrew);
            Duel.Opponents = Mathf.Clamp(Match.enemy.crew, 0, Match.enemy.Stats.MaxCrew);
            Duel.SalvageRU = Match.SalvageRU;
            // Switching to the bomb carrier keeps the generators damaged.
            Duel.Withdrawn = !Match.Finished && Duel.Target == null;
            Duel.Closed = true;
        }
        public void ChooseShips()
        {
            Fleet.Selecting=true;
            Leave("MainMenu");
        }
        void Leave(string scene)
        {
            if (leaving) return;
            leaving=true;
            SceneFade.Load(scene);
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && Match != null && !leaving && !Match.Finished) PauseMenu.Open();
        }
        void OnDestroy()
        {
            hud?.Dispose();
            view?.Dispose();
        }

        void AdvanceResult(float seconds)
        {
            if (resultShown) return;
            var winner=Match.Winner;
            // Delivering the bomb starts the escape sequence. The explosion
            // belongs there, before any return to the flight controls.
            if (Duel?.Target != null && winner == Match.player)
            {
                ReturnToFleet();
                return;
            }
            float end=SpaceView.BlastDuration+(winner!=null ? SpaceView.FocusDuration : 0);
            bool exploding=aftermath<SpaceView.BlastDuration;
            aftermath+=seconds;
            if (exploding) hud.Refresh();
            if (exploding && aftermath>=SpaceView.BlastDuration)
                sound.Victory(winner!=null ? (int)winner.hull : -1);
            view.Draw(1,seconds,aftermath);
            if (aftermath<end) return;
            resultShown=true;
            hud.ShowResult(Match,Duel != null ? ReturnToFleet : ChooseShips);
        }

        void Update()
        {
            if (leaving || SceneFade.Busy || PauseMenu.Blocked ||
                Duel != null && !Dialogue.DialogueTransition.Interactive) return;
            Layout();
            double dt = GameplayTime.Delta;
            if (Match.Finished)
            {
                AdvanceResult((float)dt);
                return;
            }
            Match.SetAspect(battlefield.aspect);
            if (arrival>0)
            {
                sound.Arrival(arrival);
                float flight=Mathf.Min(arrival,(float)dt);
                arrival-=flight;
                hud.Refresh();
                view.Draw(0,flight,arrivalSeconds:arrival);
                // Carry any time left in this frame into the combat clock.
                dt-=flight;
                if (dt<=0) return;
            }
            Vector2 mouse=Mouse.current?.position.ReadValue() ?? view.ScreenPosition(Match.enemy);
            bool inBattle=battlefield.pixelRect.Contains(mouse);
            bool Held(int i)
            {
                var b=CombatBindings.Resolve(bindings[i]);
                return b!=null && (inBattle || !(b.device is Mouse)) && (b.isPressed || b.wasPressedThisFrame);
            }
            // Latch taps on render frames with no simulation tick.
            fire|=Held(3);
            special|=Held(4);
            bool thrust=Held(0);
            reverse|=Match.player.hull==Hull.Probe && thrust;
            var pilot=new Pilot {
                thrust=thrust || reverse,
                turn=(Held(1)?1:0)-(Held(2)?1:0),
                fire=fire, special=special
            };
            if (Match.player.hull==Hull.Nemesis)
            {
                var direction=mouse-view.ScreenPosition(Match.player);
                pilot.turretHeading=!inBattle || direction.sqrMagnitude<4 ? Match.player.turret : Arena.Angle(direction);
            }
            int steps=clock.Advance(dt);
            while (steps-- > 0)
            {
                Match.Tick(pilot,Match.Target == null ? Match.Bot(Match.enemy,Match.player) : default);
                fire=special=reverse=false;
                if (Match.Finished)
                {
                    // The blast starts at the killing tick, even on a slow frame.
                    AdvanceResult((float)(steps * GameplayTime.Step + clock.Remainder));
                    return;
                }
            }
            view.Draw(clock.Alpha,(float)dt);
            hud.Refresh();
        }
    }
}
