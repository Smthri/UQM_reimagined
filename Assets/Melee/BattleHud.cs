using System;
using UQM.Title;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace UQM.Melee
{
    sealed class BattleHud : IDisposable
    {
        readonly Texture2D font;
        readonly RectTransform screen;
        readonly RectTransform pause;
        readonly Panel player, computer;
        const float SidebarWidth=240;
        static readonly Vector2 Reference=new Vector2(1440,810);
        readonly Color cyan=new Color32(98,222,255,255), orange=new Color32(255,147,78,255);
        static readonly Color Amber=new Color32(255,205,97,255);

        // Match CanvasScaler.Expand so the camera ends at the inner rail in every window.
        public static Rect Viewport(int width,int height)
        {
            float scale=Mathf.Min(width/Reference.x,height/Reference.y);
            return new Rect(0,0,1-SidebarWidth*scale/width,1);
        }

        public BattleHud(MeleeBattle game)
        {
            font=game.type;
            var ui=new GameObject("Combat HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            screen=ui.GetComponent<RectTransform>();
            ui.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=Reference;
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            new GameObject("Battle input",typeof(EventSystem),typeof(InputSystemUIInputModule));

            var strip=Rect(screen,"Pilot sidebar",-SidebarWidth/2,0,SidebarWidth,0);
            strip.anchorMin=Vector2.right;
            strip.anchorMax=Vector2.one;
            MenuFrame.Mount(strip,slim:true);
            computer=new Panel(this,strip,game.roster,game.Match.enemy,orange,true);
            player=new Panel(this,strip,game.roster,game.Match.player,cyan,false);
            pause=(RectTransform)Button(strip,"Pause","Пауза",0,0,176,PauseMenu.Open).transform;
        }

        public void Dispose()
        {
            player.Dispose();
            computer.Dispose();
        }

        internal static string Tip(Ship ship) => Tip(ship.hull,ship.Stats.Weapons);

        static string Tip(Hull hull, ShipWeapons weapons) => hull switch {
            Hull.Flagship => GameLanguage.Text("Fire all mounted guns together. Special activates installed point defense.",
                "Все орудия стреляют залпом. Спецприём включает установленную точечную оборону."),
            Hull.Guardian => GameLanguage.Text("Blazer drains your battery. Ram the enemy before it runs out.",
                "В режиме кометы энергия быстро тает. Тараньте врага, пока есть заряд."),
            Hull.Skiff => GameLanguage.Text("Get close for the auto laser. Teleport to escape danger.",
                "Подлетите ближе, и лазер выстрелит сам. В случае опасности телепортируйтесь."),
            Hull.Broodhome => GameLanguage.Text($"Hold primary to fly a crystal. Release to scatter {weapons.auxiliary.count} shards.",
                $"Пока вы держите кнопку огня, кристалл летит. Отпустите, и он расколется на {weapons.auxiliary.count} частей."),
            Hull.Avatar => GameLanguage.Text("Pull ships into laser range. Your satellites fire automatically.",
                "Притяните врага под луч лазера. Спутники стреляют сами."),
            Hull.Mauler => GameLanguage.Text($"Heavy recoil pushes you back. Burn one crew for {weapons.secondary.cost} energy.",
                $"У пушки сильная отдача. Сожгите одного члена экипажа, чтобы получить {weapons.secondary.cost} ед. энергии."),
            Hull.Cruiser => GameLanguage.Text($"Fire homing nukes at range. Use point defense within {weapons.secondary.range} units.",
                $"Издалека пускайте ядерные ракеты. В радиусе {weapons.secondary.range} ед. включайте точечную оборону."),
            Hull.Avenger => GameLanguage.Text("Cloak to break tracking. Fire to face your target and uncloak.",
                "Маскировка сбивает наведение. Выстрел снимает её и разворачивает корабль к цели."),
            Hull.Marauder => GameLanguage.Text("Hold primary to launch a blade. Release to leave a seeking mine.",
                "Зажмите кнопку огня для запуска диска. Отпустите, и он станет самонаводящейся миной."),
            Hull.Trader => GameLanguage.Text($"Hold primary to charge up to {weapons.primary.damage << weapons.primary.count} damage. Release to fire.",
                $"Зажмите кнопку огня для зарядки до {weapons.primary.damage << weapons.primary.count} ед. урона. Отпустите, чтобы выстрелить."),
            Hull.XForm => GameLanguage.Text($"Transform for {weapons.secondary.cost} energy. The faster Y-Wing fires homing missiles.",
                $"Смена формы стоит {weapons.secondary.cost} ед. энергии. Скоростной Y-корабль стреляет самонаводящимися ракетами."),
            Hull.Podship => GameLanguage.Text($"Dodge your own plasmoids. Use secondary to regrow {weapons.secondary.count} crew.",
                $"Уклоняйтесь от своих плазмоидов. Спецприём восстанавливает экипаж на {weapons.secondary.count} чел."),
            Hull.Nemesis => GameLanguage.Text("Aim the howitzer with the mouse. Use secondary to send a marine.",
                "Наводите гаубицу мышью. Спецприём отправляет десантника на абордаж."),
            Hull.Fury => GameLanguage.Text($"Use secondary to insult the enemy and recharge {weapons.secondary.cost} energy.",
                $"Спецприём оскорбляет врага и восстанавливает {weapons.secondary.cost} ед. энергии."),
            Hull.Scout => GameLanguage.Text($"Press secondary {weapons.secondary.count} times to self-destruct. Get close first!",
                $"Для самоподрыва нажмите кнопку спецприёма {weapons.secondary.count} раз. Сначала подлетите поближе!"),
            Hull.Probe => GameLanguage.Text("Tap thrust to reverse. Use secondary near asteroids to recharge.",
                "Нажмите тягу для разворота. Спецприём у астероида восстанавливает заряд."),
            Hull.Eluder => GameLanguage.Text("Fire homing missiles backwards while flying away.",
                "Уходя от погони, пускайте самонаводящиеся ракеты назад."),
            Hull.Blade => GameLanguage.Text("Hold secondary and use the turn keys to strafe without changing aim.",
                "Удерживайте кнопку спецприёма и нажимайте клавиши поворота для движения боком."),
            Hull.Penetrator => GameLanguage.Text("Lure enemy crew into space. Fly over them to pick them up.",
                "Выманите вражеский экипаж в космос. Подлетите ближе, чтобы забрать его на борт."),
            Hull.Torch => GameLanguage.Text("Use the afterburner to leave a burning trail for pursuers.",
                "Включите форсаж, чтобы оставить огненный след на пути преследователей."),
            Hull.Drone => GameLanguage.Text("The cone blocks incoming shots. Use secondary to jump backwards.",
                "Конус останавливает снаряды. Спецприём позволяет отскочить назад."),
            Hull.Dreadnought => GameLanguage.Text("Fighters cost one crew each. Survivors return to your ship.",
                "На каждый истребитель нужен один пилот. Выжившие вернутся на корабль."),
            Hull.Jugger => GameLanguage.Text("Shield just before impact to turn damage into energy.",
                "Включите щит перед попаданием, чтобы превратить урон в энергию."),
            Hull.Intruder => GameLanguage.Text("Slow the enemy with limpets, then finish them with the laser.",
                "Замедлите врага минами-липучками и добейте лазером."),
            Hull.Terminator => GameLanguage.Text("Time the shield to block incoming fire and save energy.",
                "Чтобы сберечь энергию, включайте щит перед самым попаданием."),
            _ => GameLanguage.Text("Get close and face the enemy to hit with the tongue.",
                "Сблизьтесь с врагом и повернитесь к нему носом, чтобы ударить языком.")
        };

        static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
        {
            var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent,false);
            t.sizeDelta=new Vector2(w,h);
            t.anchoredPosition=new Vector2(x,y);
            return t;
        }

        static Image Box(Transform parent,string name,float x,float y,float w,float h,Color tint)
        {
            var image=Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
            image.color=tint;
            image.raycastTarget=false;
            return image;
        }

        SetupText Label(Transform parent,string text,float x,float y,float w,float h,Color tint)
        {
            var label=Rect(parent,text,x,y,w,h).gameObject.AddComponent<SetupText>();
            label.atlas=font;
            label.color=tint;
            label.raycastTarget=false;
            label.Text=text;
            return label;
        }

        Button Button(Transform parent,string name,string russian,int x,int y,int width,Action click) =>
            MenuButton.Create(parent,name,x,y,width,50,GameLanguage.Text(name,russian),click,26);

        sealed class Meter
        {
            readonly RectTransform level;
            readonly SetupText value;
            int previous=-1;

            public Meter(BattleHud hud,Transform parent,string label,string russian,int x,Color tint)
            {
                // Leave the piping clear even for the full Russian energy label.
                int captionX = x < 0 ? -77 : 77;
                hud.Label(parent,GameLanguage.Text(label,russian),captionX,91,62,17,tint);
                var rim=Box(parent,label+" meter",x,29,24,100,TitlePanel.Edge).rectTransform;
                Box(rim,"Track",0,0,21,97,TitlePanel.Graphite);
                level=Box(rim,"Level",0,-47,17,94,tint).rectTransform;
                level.pivot=new Vector2(.5f,0);
                Box(level,"Highlight",-7,0,3,94,new Color(1,1,1,.29f));
                Box(level,"Shade",7,0,3,94,new Color(0,0,0,.22f));
                value=hud.Label(parent,"",x,-35,46,21,Color.white);
            }

            public void Refresh(int current,int capacity)
            {
                // Numbers are exact at the tick. The continuous gauge catches up
                // within a sixth of a second, even for a full battery discharge.
                float target=Mathf.Clamp01((float)current/capacity);
                float height=level.localScale.y;
                if (height!=target)
                {
                    height=previous<0 ? target : Mathf.MoveTowards(height,target,6*GameplayTime.Delta);
                    level.localScale=new Vector3(1,height,1);
                }
                if (previous==current) return;
                previous=current;
                value.Text=current.ToString();
            }
        }

        sealed class Panel
        {
            readonly Ship s;
            public bool Destroyed => s.crew<=0;
            readonly Portrait portrait;
            readonly Image[] emitters;
            readonly SetupText name, status;
            readonly Meter crew, energy;
            readonly RawImage vessel;
            readonly RenderTexture fitted;
            readonly SolarSystem.SaMatraPortrait fortress;
            public void Dispose()
            {
                fortress?.Dispose();
                if (fitted) UnityEngine.Object.Destroy(fitted);
            }

            public Panel(BattleHud hud,RectTransform strip,Texture2D roster,Ship ship,Color color,bool cpu)
            {
                s=ship;
                var panel=Rect(strip,cpu ? "Computer" : "Player",0,cpu ? 18 : -18,SidebarWidth-4,352);
                panel.anchorMin=panel.anchorMax=new Vector2(.5f,cpu ? .75f : .25f);
                hud.Label(panel,cpu ? GameLanguage.Text("COMPUTER","КОМПЬЮТЕР") : GameLanguage.Text("PLAYER","ИГРОК"),
                    0,155,119,18,color);
                for (int sign=-1;sign<=1;sign+=2)
                    Box(panel,"Accent",sign*83,155,40,3,color);
                name=hud.Label(panel,"",0,123,216,23,Color.white);

                // The original places a ship between two upright gauges.
                vessel=Rect(panel,"Ship",0,31,134,134).gameObject.AddComponent<RawImage>();
                vessel.raycastTarget=false;
                if (s.hull == Hull.SaMatra)
                {
                    fitted = new RenderTexture(416,208,24) { name="Sa-Matra" };
                    fortress = new SolarSystem.SaMatraPortrait(fitted,s.arena.Target);
                    vessel.texture=fitted;
                    vessel.rectTransform.sizeDelta = new Vector2(208,104);
                    hud.Label(panel,GameLanguage.Text("GENERATORS","ГЕНЕРАТОРЫ"),0,-52,190,18,color);
                    emitters = new Image[Fortress.Count];
                    for (int i=0; i<emitters.Length; ++i)
                        emitters[i] = Box(panel,"Generator " + (i+1),-84+24*i,-86,18,22,TitlePanel.Graphite);
                    status=hud.Label(panel,"",0,-133,219,18,color);
                    return;
                }
                if (s.hull == Hull.Flagship)
                {
                    fitted = new RenderTexture(268,268,24) { name="Flagship in combat" };
                    SolarSystem.FlagshipStatus.Draw(s.loadout,fitted);
                    vessel.texture=fitted;
                }
                else
                {
                    vessel.texture=roster;
                    int index=s.BaseIndex;
                    vessel.uvRect=new Rect(index%5*.2f,index/5*.2f,.2f,.2f);
                }
                crew=new Meter(hud,panel,"Crew","Экипаж",-86,new Color32(105,231,119,255));
                energy=new Meter(hud,panel,"Energy","Энергия",86,new Color32(255,196,76,255));

                Box(panel,"Bezel",0,-100,177,102,TitlePanel.Edge);
                Box(panel,"Recess",0,-100,173,98,Color.black);
                portrait=new Portrait(Rect(panel,"Captain",0,-100,165,90),s);
                status=hud.Label(panel,"",0,-165,214,18,color);
            }

            public void Refresh()
            {
                if (emitters != null)
                {
                    var target = s.arena.Target;
                    fortress.Refresh();
                    name.Text=ShipLabels.Name(s.Stats);
                    for (int i=0; i<emitters.Length; ++i)
                        emitters[i].color = Color.Lerp(new Color(.11f,.15f,.21f),new Color(.25f,1,.56f),
                            target.Nodes[i].hp / (float)Fortress.HitPoints);
                    string message = Destroyed ? GameLanguage.Text("DESTROYED","УНИЧТОЖЕНА") :
                        target.Generators > 0 ? GameLanguage.Text("Gate shielded","Ворота закрыты") :
                        s.arena.player.hull == Hull.Flagship ? GameLanguage.Text("Enter the gate","Входите в ворота") :
                        GameLanguage.Text("Send the flagship","Вызовите флагман");
                    if (status.Text != message) status.Text = message;
                    return;
                }
                portrait.Refresh();
                var stats=s.Stats;
                string shipName=ShipLabels.Name(stats);
                if (name.Text!=shipName) name.Text=shipName;
                crew.Refresh(s.crew,stats.MaxCrew);
                energy.Refresh(s.energy,stats.Energy);
                if (Destroyed) vessel.color=Color.gray;
                string text=Destroyed ? GameLanguage.Text("DESTROYED","УНИЧТОЖЕН") :
                    s.confusion>0 ? GameLanguage.Text("CONFUSED","ДЕЗОРИЕНТАЦИЯ") :
                    s.cloaked ? GameLanguage.Text("CLOAKED","МАСКИРОВКА") :
                    s.hull==Hull.Blade && s.input.special ? GameLanguage.Text("STRAFE","БОКОВОЙ ХОД") :
                    s.shield>0 ? GameLanguage.Text("SHIELD","ЩИТ") :
                    s.boarders>0 ? GameLanguage.Text("MARINES ABOARD","АБОРДАЖ") :
                    s.limpets>0 ? GameLanguage.Text("LIMPETS ATTACHED","МИНЫ НА КОРПУСЕ") :
                    s.switches>0 ? GameLanguage.Text("GLORY DEVICE ARMED","ВЗРЫВАТЕЛЬ ВЗВЕДЁН") :
                    s.charging>0 ? GameLanguage.Text("CHARGING","НАКОПЛЕНИЕ ЗАРЯДА") :
                    s.hull==Hull.DamagedAvenger ? GameLanguage.Text("CLOAK DAMAGED","ОТКАЗ МАСКИРОВКИ") : "";
                if (status.Text!=text) status.Text=text;
            }
        }

        public void Refresh()
        {
            player.Refresh();
            computer.Refresh();
            if (player.Destroyed || computer.Destroyed) pause.gameObject.SetActive(false);
        }

        public void ShowResult(Arena arena, Action proceed)
        {
            var winner=arena.Winner;
            var title=Label(screen,GameLanguage.Text("Draw","Ничья"),-SidebarWidth/2,0,1100,60,Color.white);
            title.rectTransform.anchorMin=title.rectTransform.anchorMax=new Vector2(.5f,.78f);
            if (winner != null)
            {
                title.color=winner==arena.player ? cyan : orange;
                string name=ShipLabels.Name(winner.Stats);
                title.Text=GameLanguage.Text(name+" wins!",$"Побеждает {name}!");
            }

            // Keep the center of the camera clear for the surviving ship.
            var result=Rect(screen,"Battle result",-SidebarWidth/2,0,520,158);
            result.anchorMin=result.anchorMax=new Vector2(.5f,.205f);
            MenuFrame.Mount(result,slim:true);
            if (!arena.InEncounter && (arena.player.hull == Hull.Flagship || arena.enemy.hull == Hull.Flagship))
            {
                // Two identically named flagships can face one another here.
                string side = winner == null ? GameLanguage.Text("Super Melee","Супербой") :
                    winner == arena.player ? GameLanguage.Text("Player","Игрок") : GameLanguage.Text("Computer","Компьютер");
                Label(result,side,0,31,410,34,title.color);
            }
            else
            {
                int ru=arena.SalvageRU;
                var value=Label(result,GameLanguage.Text($"Salvage   {ru} RU",$"Собрано   {ru} РЕ"),
                    0,31,410,34,ru>0 ? Amber : Color.white);
                value.name="Salvage";
            }
            Button(result,"Continue","Продолжить",0,-34,310,proceed).Select();
            if (arena.InEncounter && arena.player.hull == Hull.Flagship && arena.player.crew == 0)
                Label(result,GameLanguage.Text("Flagship lost. Load your last save to try again.",
                    "Флагман потерян. Загрузите последнее сохранение, чтобы повторить попытку."),
                    0,-100,1050,22,Color.white);
            MenuEntrance.Play(result);
        }
    }
}
