using System;

namespace CoopHell
{
    public enum BattlePhase { Countdown, Active, Closing, Reward, Turn, Finishing, Won, Lost }

    // The rotating stage owns the only clock. A suspended room keeps its pose, objective,
    // cooldowns and RNG. Form corrections affect tools, never permanent body mutations.
    public sealed class BossRoom
    {
        public sealed class Sector
        {
            public readonly int Index,Mode;
            public int Visits {get;internal set;}
            public bool Sealed {get;internal set;}
            public readonly Match Branch;
            public readonly CartRoom Cart;
            public readonly ClassicRoom Classic;
            public int Complete {get{return Branch?.Complete??Classic?.Complete??Cart.Complete;}}
            public double Elapsed {get{return Branch?.Elapsed??Classic?.Elapsed??Cart.Elapsed;}}
            internal Sector(int i,string branch,BossRoom owner)
            {
                Index=i;Visits=i==0?1:0;
                var rules=owner.rules;var rng=owner.random;var body=owner.Body;
                var seed=owner.Seed;var forms=owner.Forms;int need=owner.Needed;
                if(i>0&&!string.IsNullOrEmpty(branch))
                {
                    Branch=new Match(rules,branch,unchecked(seed+(uint)i*97),body,forms[0],forms[1],true,need);
                    Branch.Sound+=owner.Emit;
                    return;
                }
                // Even a single candidate consumes one roll in the web build.
                Mode=rng.Index(i==1?1:3);
                if(i==0)
                {
                    Cart=new CartRoom(rules,seed,body,forms[0],forms[1],Mode,true,need,shared:rng);
                    Cart.Sound+=owner.Emit;
                    return;
                }
                if(i==1)Classic=new ForgeRoom(rules,seed,body,forms[0],forms[1],true,need,shared:rng);
                else Classic=new PrisonRoom(rules,seed,body,forms[0],forms[1],true,need,shared:rng);
                Classic.Sound+=owner.Emit;
            }
            internal void Set(int i,string form)
            {
                Branch?.Bind(i,form);Cart?.SetForm(i,form);Classic?.SetForm(i,form);
            }
            internal void Release()
            {
                Branch?.ReleaseInputs();Cart?.ReleaseInputs();Classic?.ReleaseInputs();
            }
            internal void Tick(double dt,InputFrame a,InputFrame b)
            {
                if(Branch!=null)Branch.Tick(dt,a,b);
                else if(Cart!=null)Cart.Tick(dt,a,b);
                else Classic.Tick(dt,a,b);
            }
        }

        readonly Rules rules;
        readonly RoomRandom random;
        public readonly uint Seed;
        public readonly bool Endless;
        public readonly int Needed;
        public readonly double Duration;
        public readonly Body Body;
        public readonly string[] Forms=new string[2];
        public readonly Sector[] Sectors=new Sector[3];
        public readonly FreezeClock Freeze;
        public event Action<string> Sound;
        public BattlePhase Phase {get;private set;}=BattlePhase.Countdown;
        public Outcome Result {get;private set;}
        public bool Restored {get;private set;}
        public int Stage {get;private set;}
        public Sector Current {get{return Sectors[Stage];}}
        public int Total {get{return Sectors[0].Complete+Sectors[1].Complete+Sectors[2].Complete;}}
        public int Sealed {get;private set;}
        public double Elapsed {get;private set;}
        public double TimeLeft {get;private set;}
        public double VisitTime {get;private set;}
        public double VisitLimit
        {
            get
            {
                var cart=Current.Cart;
                if(cart!=null&&(cart.Complete==1||cart.Jumped&&cart.Stopped))return 22;
                return Current.Branch!=null?20:Stage==1?17:11.5;
            }
        }
        public double Rotation {get{return rotation+(Phase==BattlePhase.Turn?direction*Progress:0);}}
        public double Countdown {get;private set;}=CountDuration;
        public double Progress {get;private set;}
        public double EndTime {get;private set;}
        public int Destination {get;private set;}=-1;
        public int FixSeat {get;private set;}=-1;
        public string FixTarget {get;private set;}
        public double FixAge {get;private set;}
        public double SpellTime {get;private set;}
        public bool Holding {get;private set;}
        public bool Warning {get{return Destination>=0&&Phase==BattlePhase.Active;}}
        public double WarningTime {get{return Warning?Math.Max(0,TurnWarning+announced-Elapsed):0;}}
        int visitUnits,rotation,direction;
        double announced;
        const double CountDuration=1.2, CloseDuration=.90, TurnDuration=1.34, TurnWarning=1.82;
        public BossRoom(Rules rules,uint seed,Body body,string[] branches=null,string left=null,string right=null,
                        bool endless=false,double duration=0,int needed=2)
        {
            this.rules=rules;Seed=seed;Body=body??new Body(rules);Endless=endless;
            if(needed<=0)throw new ArgumentOutOfRangeException(nameof(needed));
            Needed=needed;Duration=TimeLeft=duration>0?duration:endless?110:90;
            Forms[0]=left??Body.Form(0);Forms[1]=right??Body.Form(1);
            random=new RoomRandom(seed);
            Freeze=new FreezeClock(rules,20);Freeze.Grant(Body);
            for(int i=0;i<3;i++)Sectors[i]=new Sector(i,branches!=null&&i<branches.Length?branches[i]:null,this);
            random.Index(3); // Same stream position as the legacy random curse draw.
        }
        void Emit(string name){Sound?.Invoke(name);}
        void Bind(int i,string id)
        {
            Forms[i]=id;
            foreach(var sector in Sectors)sector.Set(i,id);
        }
        void Announce()
        {
            int prev=(Stage+2)%3,next=(Stage+1)%3;
            int a=Sectors[prev].Complete>=Needed?int.MaxValue:Sectors[prev].Visits;
            int b=Sectors[next].Complete>=Needed?int.MaxValue:Sectors[next].Visits;
            if(a==int.MaxValue&&b==int.MaxValue){Destination=-1;return;}
            int pick=random.Index(a==b?2:1);
            direction=a<b||a==b&&pick==0?-1:1;
            Destination=direction<0?prev:next;announced=Elapsed;
        }
        void Turn()
        {
            if(Destination<0)throw new InvalidOperationException("No live sector to turn to");
            Progress=0;Phase=BattlePhase.Turn;
        }
        void Close()
        {
            if(!Warning)Announce();
            Phase=BattlePhase.Closing;Progress=0;
        }
        void Finale()
        {
            Restored=!Endless&&Body.Restored;
            Phase=BattlePhase.Finishing;Destination=-1;
        }
        // Apply Story.SealReward to the shared Body first, including the final seal.
        public bool Resume(double bonusTime=0)
        {
            if(Phase!=BattlePhase.Reward)return false;
            TimeLeft+=Math.Max(0,bonusTime);
            Freeze.Grant(Body);Sectors[0].Cart.Refresh();
            if(Sealed==3)Finale();
            else { Announce();Turn(); }
            return true;
        }
        int Mismatch(){return Current.Branch?.Board.Mismatch(Forms[0],Forms[1])??-1;}
        bool Fix()
        {
            if(Current.Complete>=Needed||FixSeat>=0)return false;
            FixSeat=Mismatch();
            if(FixSeat<0)return false;
            var board=Current.Branch.Board;
            FixTarget=FixSeat==0?board.left[0]:board.right[0];
            Holding=true;FixAge=0;SpellTime=rules.transform.cast-.32;
            return true;
        }
        static double Segment(double t,double a,double b,double u,double v)
        { return u+(v-u)*FloorPoint.Clamp((t-a)/(b-a),0,1); }
        void AdvanceSpell(double wall)
        {
            if(FixSeat<0)return;
            var t=rules.transform;var f=rules.fixTiming;
            double old=SpellTime,x=FixAge+=wall;
            SpellTime=x<f.impact?Segment(x,0,f.impact,t.cast-.32,t.impact):
                      x<f.@lock?Segment(x,f.impact,f.@lock,t.impact,t.@lock):
                      x<f.bind?Segment(x,f.@lock,f.bind,t.@lock,t.bind):
                      Segment(x,f.bind,f.duration,t.bind,t.duration);
            if(old<t.bind&&SpellTime>=t.bind)Bind(FixSeat,FixTarget);
            Holding=SpellTime<t.bind||Mismatch()>=0;
            if(SpellTime>=t.duration)ClearSpell();
        }
        void ClearSpell(){FixSeat=-1;FixTarget=null;FixAge=SpellTime=0;Holding=false;}
        void Finish(double wall)
        {
            var cue=Restored?rules.trueFinale:rules.victory;
            double previous=EndTime;EndTime=Math.Min(cue.duration,EndTime+wall);
            bool Reached(double at){return previous<at&&EndTime>=at;}
            if(Restored&&Reached(cue.grab))Emit("coopCombo");
            if(Reached(Restored?cue.swap:cue.bind))
            {
                Bind(0,"sword");Bind(1,"wand");
                if(Restored)Emit("cartUpgrade");
                Emit("note2");
            }
            if(Reached(cue.attack))Emit("spell");
            if(Reached(cue.impact))Emit("hit");
            if(EndTime>=cue.duration){Phase=BattlePhase.Won;Result=Outcome.Won;}
        }
        public Outcome Tick(double dt,InputFrame a,InputFrame b,double wall=-1)
        {
            if(Result!=Outcome.Playing)return Result;
            if(wall<0)wall=dt;
            if(dt<0||double.IsNaN(dt)||double.IsInfinity(dt)||double.IsNaN(wall)||double.IsInfinity(wall))
                throw new ArgumentOutOfRangeException(nameof(dt));
            Elapsed+=wall;
            switch(Phase)
            {
                case BattlePhase.Reward: return Result;
                case BattlePhase.Finishing: Finish(wall);return Result;
                case BattlePhase.Turn:
                    Progress=Math.Min(1,Progress+wall/TurnDuration);
                    if(Progress>=1)
                    {
                        Stage=Destination;Destination=-1;rotation+=direction;Current.Visits++;
                        Phase=BattlePhase.Countdown;Countdown=CountDuration;
                    }
                    return Result;
                case BattlePhase.Countdown:
                    Countdown=Math.Max(0,Countdown-wall);
                    if(Countdown<=0)
                    {
                        Phase=BattlePhase.Active;VisitTime=0;visitUnits=Current.Complete;
                        Current.Release();Fix();
                    }
                    return Result;
                case BattlePhase.Closing:
                    AdvanceSpell(wall);
                    Progress=Math.Min(1,Progress+wall/CloseDuration);
                    if(Progress<1||FixSeat>=0)return Result;
                    Current.Sealed=true;Sealed++;
                    if(!Endless){Phase=BattlePhase.Reward;Destination=-1;}
                    else if(Sealed==3)Finale();
                    else Turn();
                    return Result;
            }
            if(Holding)Current.Release();
            else if(Current.Complete<Needed)
            {
                double step=Math.Min(dt,TimeLeft);
                double held=Freeze.Step(wall,TimeLeft,a.Freeze,b.Freeze);
                if(Freeze.Started)Emit("spell");
                TimeLeft=Math.Max(0,TimeLeft-(wall-held));VisitTime+=wall;
                Current.Tick(step,a,b);
            }
            AdvanceSpell(wall);
            if(TimeLeft==0&&Total<3*Needed)
            {
                ClearSpell();Destination=-1;Phase=BattlePhase.Lost;return Result=Outcome.Lost;
            }
            var prison=Current.Classic as PrisonRoom;
            bool warden=prison!=null&&prison.Task==PrisonRoom.Objective.Warden;
            if(warden)Destination=-1;
            if(FixSeat>=0)
            {
                if(Current.Complete>=Needed&&SpellTime>=rules.transform.bind)Close();
                return Result;
            }
            if(Fix())return Result;
            if(Current.Complete>=Needed){Close();return Result;}
            if(Warning)
            {
                if(Elapsed-announced>=TurnWarning)Turn();
                return Result;
            }
            bool crossing=prison!=null&&prison.Task==PrisonRoom.Objective.Bridge&&
                Array.TrueForAll(prison.Trails,t=>t.Active||t.Done);
            if(!warden&&!crossing&&(VisitTime>=VisitLimit-TurnWarning||Stage!=0&&Current.Complete>visitUnits))
                Announce();
            return Result;
        }
    }
}
