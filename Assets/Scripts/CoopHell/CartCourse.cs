using System;
using System.Collections.Generic;

namespace CoopHell
{
    public enum RailPhase { Boarding, Rails, Ambush, Braking, Resolving, Won, Lost }
    public enum Obstacle { Rock, Pit, Monster, Ward, Skeleton, Bolt }
    public enum RailState { Hidden, Ahead, Windup, Broken, Passed, Hit }
    public sealed class RailHazard
    {
        public Obstacle Type;
        public RailState State;
        public int Id,Lanes,Pattern,Steps,Index,StrikeLane;
        public double At,Ahead,Lane,Windup,SnaredUntil,SnareAhead,TagUntil,DouseUntil,BurnUntil,ExposedUntil,Light;
        public bool Warning,Armed,Pending,Launched,Snared,Dodge,Overheated;
        public string TagForm;
        public bool Creature { get{return Type==Obstacle.Monster||Type==Obstacle.Ward||Type==Obstacle.Skeleton;} }
        public bool Dual {get{return Type==Obstacle.Skeleton;}}
        public int Owner {get{return Dual?(Pattern>>Index)&1:Type==Obstacle.Monster?0:Type==Obstacle.Ward?1:-1;}}
        public bool Resolved {get{return State>=RailState.Broken;}}
        public bool Attackable {get{return State==RailState.Windup||Type==Obstacle.Bolt&&Launched&&!Resolved;}}
        public bool Covers(int lane){return (Lanes&(1<<lane))!=0;}
        public bool Occupies(double lane)
        {
            for(int i=0;i<3;i++)if(Covers(i)&&Math.Abs(lane-i)<.53)return true;
            return false;
        }
    }
    public sealed partial class CartRoom
    {
        public sealed class Actor
        {
            public double X,Z,Board;
            internal double EntryX,EntryZ;
            public bool Boarded {get{return Board==1;}}
        }
        public sealed class Motion
        {
            public string Phase,Form;
            public double Age,Duration,FromLane,ToLane,FromAt,ToAt,At,Lane;
            public RailHazard Target;
            internal ulong lit;
        }
        readonly struct Tune
        {
            public readonly double Cruise,Max,Acceleration,Steering,Reach,Melee;
            public Tune(double cruise,double max,double acceleration,double steering,double reach,double melee)
            {Cruise=cruise;Max=max;Acceleration=acceleration;Steering=steering;Reach=reach;Melee=melee;}
        }
        static readonly Tune[] tunes={
            new Tune(6.35,10.3,4.7,3.7,19,6.35),
            new Tune(5.90,9.65,4.3,3.5,20,6.10),
            new Tune(6.77,10.8,5.15,4.3,19.5,6.80)
        };
        readonly Tune tune;
        readonly RoomRandom retry;
        readonly Rules rules;
        public readonly Body Body;
        public readonly int Mode,Needed,MaxHealth;
        public readonly bool Trial,Endless;
        public readonly double Length,Duration;
        public readonly FreezeClock Freeze;
        public readonly Actor[] Actors={new Actor(),new Actor()};
        public readonly string[] Forms=new string[2];
        public readonly Motion[] Combat=new Motion[2];
        public readonly Motor[] Motors=new Motor[2];
        public readonly List<RailHazard> Hazards=new List<RailHazard>(40);
        readonly double[] cooldown=new double[2];
        readonly InputFrame[] inputs=new InputFrame[2];
        readonly bool[] jumpHeld=new bool[2],blocked=new bool[2],spent=new bool[2];
        readonly double[] until={double.NegativeInfinity,double.NegativeInfinity};
        public RailPhase Phase {get;private set;}
        public Outcome Result {get;private set;}
        public Outcome Pending {get;private set;}
        public string Reason {get;private set;}
        public double Elapsed {get;private set;}
        public double PhaseTime {get;private set;}
        public double TimeLeft {get;private set;}
        public double Speed {get;private set;}
        public double Distance {get;private set;}
        public double Lane {get;private set;}=1;
        public int TargetLane {get;private set;}=1;
        public int StopLane {get;private set;}
        public double Brake {get;private set;}
        public bool Stopped {get{return Brake>=.65;}}
        public int Health {get;private set;}
        public int Complete {get;private set;}
        public double Boost {get;private set;}
        public double Jump {get;private set;}
        public double Reset {get;private set;}
        public double Flash {get;private set;}
        public double GuardCooldown {get;private set;}
        public bool GuardReady {get;private set;}
        public bool Jumped {get;private set;}
        public RailHazard Pit {get;private set;}
        public double Ram {get{return ram;}}
        public double Hop {get{return hopTime>0?Math.Sin(Math.PI*(1-hopTime/.30)):0;}}
        public double MeleeRange {get{return Melee(Forms[0]);}}
        public double SpellRange {get{return Range(Forms[1]);}}
        public event Action<string,int> Signal;
        public event Action<string> Sound;
        double ram,laneWait,jumpAge,hopTime;
        int heated;
        const double GapRadius=2.07,Chase=2.55,BoltSpeed=6.8;
        static double Clamp(double v,double lo=0,double hi=1){return FloorPoint.Clamp(v,lo,hi);}
        static double Move(double v,double to,double step){return v+Clamp(to-v,-step,step);}
        static double Ease(double t){return t*t*(3-2*t);}
        bool Wears(int i,string id){return Forms[i]==id&&Body.Mutations[i]==id;}
        double DodgeScale
        {
            get{
                int n=0;
                for(int i=0;i<2;i++){if(Body.Has(i,"leftLeg"))n++;if(Body.Has(i,"rightLeg"))n++;}
                return 1+n*.5*rules.dodgeBonus;
            }
        }
        public CartRoom(Rules rules,uint seed,Body body=null,string left=null,string right=null,
                        int mode=0,bool trial=false,int needed=0,bool endless=false,double duration=0,RoomRandom shared=null)
        {
            this.rules=rules;Body=body??new Body(rules);Mode=mode;tune=tunes[mode];
            Trial=trial||endless;Endless=endless;Needed=needed>0?needed:Trial?2:1;
            Duration=TimeLeft=duration>0?duration:Trial?92:108;
            Length=Trial?43:640;MaxHealth=Health=Trial?3:5;
            Phase=Trial?RailPhase.Rails:RailPhase.Boarding;Speed=Trial?tune.Cruise:0;
            Forms[0]=FormTools.Family(left??Body.Form(0));Forms[1]=FormTools.Family(right??Body.Form(1));
            for(int i=0;i<2;i++)
            {
                Actors[i].X=(i==0?-1:1)*(Trial?.55:1.64);
                Actors[i].Z=Trial?.13:1.16;Actors[i].Board=Trial?1:0;
            }
            var rng=shared??new RoomRandom(seed,0xf33893a1u);
            double stop=rng.Next();
            if(Trial)retry=new RoomRandom((uint)(stop*4294967296.0),0xf33893a1u);
            StopLane=(int)(stop*3);
            if(!Trial||Endless)Freeze=new FreezeClock(rules);
            Course(rng,Trial?stop:(double?)null);Refresh();
        }
        public void SetForm(int i,string id)
        {
            if(Forms[i]==id)return;
            Forms[i]=FormTools.Family(id);Motors[i]=default;Refresh();
        }
        public void ReleaseInputs(){Motors[0]=Motors[1]=default;}
        public void Refresh()
        {
            Freeze?.Grant(Body);GuardReady=CanGuard();UpdateHazards();
        }
        void Course(RoomRandom rng,double? roll=null)
        {
            Hazards.Clear();
            void Add(Obstacle type,int at,int lane=-1,int mask=0)
            {
                if(lane<0)lane=rng.Index(3);
                int n=Trial?2:at<300?3:4;
                int code=type==Obstacle.Skeleton?1+(int)((roll??rng.Next())*((1<<n)-2)):0;
                var h=new RailHazard{Id=Hazards.Count,Type=type,At=at,Ahead=at,Lane=lane,
                    Lanes=mask!=0?mask:1<<lane,Pattern=code,Steps=n};
                h.State=h.Creature?RailState.Hidden:RailState.Ahead;
                Hazards.Add(h);
            }
            const Obstacle rock=Obstacle.Rock,pit=Obstacle.Pit,bolt=Obstacle.Bolt,skeleton=Obstacle.Skeleton;
            if(Trial)
            {
                Add(rock,6);Add(pit,14,1,7);
                Add(Mode==0?Obstacle.Monster:Mode==1?Obstacle.Ward:skeleton,36);
                return;
            }
            Add(rock,23+rng.Index(3),1);
            int shelf=rng.Index(3),a=shelf==0?1:0,b=shelf==2?1:2;
            if(rng.Next()<.5){int swap=a;a=b;b=swap;}
            Add(rock,44,shelf);Add(pit,68,1,7);Add(rock,93,a);Add(pit,113+rng.Index(3),b);
            Add(rock,139+rng.Index(5));
            var first=rng.Next()<.5?Obstacle.Monster:Obstacle.Ward;
            var second=first==Obstacle.Monster?Obstacle.Ward:Obstacle.Monster;
            Add(first,166+rng.Index(5));Add(second,193+rng.Index(5));
            Add(skeleton,211+rng.Index(4));Add(bolt,237,(shelf+1)%3);
            Add(rock,254,b);Add(pit,269,1,7);
            int start=shelf==0?2:0,last=2-start;
            void Gate(int at,int safe){Add(rock,at,1,7^(1<<safe));}
            Gate(278,start);Gate(289,last);Add(pit,296,1,7);Add(skeleton,319);Add(first,343);Add(second,354);
            Gate(366,start);Add(pit,374,1,7);Add(bolt,382,start);Add(skeleton,401+rng.Index(4));
            Gate(419,last);Add(pit,428,1,7);Add(second,448);Add(first,459);Gate(471,start);
            Gate(482,last);Add(pit,490,1,7);Add(bolt,498,last);Add(skeleton,514);Gate(535,start);
            Add(bolt,548,start);Add(first,558);Add(second,569);Gate(579,last);Add(pit,587,1,7);Add(skeleton,612);
        }
        void Emit(string id,int i=-1)
        {
            Signal?.Invoke(id,i);
            bool platform=Trial&&!Endless;
            if(id=="swing"||id=="shot")
            {
                string f=Forms[i];
                if(platform||!(f=="hammer"||f=="lantern"||f=="crystal"||f=="key"))Sound?.Invoke(FormTools.Sound(f));
            }
            else if(id=="grapple")Sound?.Invoke("formRope");
            else if(id=="rockBreak"||id=="shieldBlock"||id=="coopCombo"||id=="quenchSteam"||
                    id=="prismBounce"||id=="lanternBeam"||id=="rhythmHit")Sound?.Invoke(id);
            else if(!platform)
            {
                string effect=null;
                switch(id)
                {
                    case "switch":effect="cartSwitch";break;
                    case "land":effect="cartLand";break;
                    case "jump":effect="cartJump";break;
                    case "teamHit":effect="cartShield";break;
                    case "break":effect="cartBreak";break;
                    case "hit":effect="cartHit";break;
                    case "intercept":case "dodge":effect="cartParry";break;
                    case "hostileShot":case "windup":effect="cartHostileShot";break;
                    case "ambush":effect="cartAmbush";break;
                    case "braking":effect="cartBrake";break;
                    case "rails":effect="cartDepart";break;
                    case "timeFreeze":effect="spell";break;
                    case "snare":effect="formRope";break;
                    case "shockwave":effect="rockBreak";break;
                    case "formHammer":case "formCrystal":case "formLantern":case "formKey":effect=id;break;
                }
                if(effect!=null)Sound?.Invoke(effect);
            }
        }
        void Change(RailPhase next)
        {
            Phase=next;PhaseTime=0;Emit(next.ToString().ToLowerInvariant());
        }
        void Finish(Outcome outcome,string reason)
        {
            Pending=outcome;Reason=reason;Combat[0]=Combat[1]=null;Change(RailPhase.Resolving);
        }
    }
}
