using System;

namespace CoopHell
{
    public struct InputFrame
    {
        public double X, Y;
        public bool Held, Pressed, Freeze;
        public InputFrame(double x, double y, bool held, bool pressed, bool freeze=false)
        {
            X=Math.Max(-1,Math.Min(1,x)); Y=Math.Max(-1,Math.Min(1,y));
            Held=held; Pressed=pressed; Freeze=freeze;
        }
    }
    public sealed class Seat
    {
        public double X,Y,LookX,LookY;
        public bool Moving;
        public Seat(double x,double y) { X=x; Y=y; }
        public void Shift(double dx) { X=Math.Max(172,Math.Min(788,X+dx)); }
    }
    public enum Outcome { Playing, Won, Lost }

    // Step a simulation using one pair of input frames. Pressed is an edge, Held is a level.
    // The host provides the boss clock, pauses the inactive sectors and resolves victory.
    public sealed partial class Match
    {
        readonly Rules rules;
        readonly Seeded random;
        readonly bool boss;
        readonly bool[] freeze = new bool[2], granted = new bool[2];
        readonly string[] forms;
        Action layoutNative;
        Action<double, InputFrame, InputFrame, bool> stepNative;
        bool firstHeld, secondHeld, releaseFirst, releaseSecond;
        public string Form(int player) { return forms[player]; }
        internal void Bind(int seat,string form)
        {
            if (forms[seat]==form)return;
            forms[seat]=form;
            if (seat!=1)return;
            if (Sled!=null){ Sled.Thrusting=false;PlacePassengers(); }
            if (Sluice!=null)Sluice.Charge=0;
        }
        public bool Released(int player) { return player==0?releaseFirst:releaseSecond; }
        public void ReleaseInputs(){firstHeld=secondHeld=releaseFirst=releaseSecond=false;}
        public readonly Body Body;
        public readonly Board Board;
        public readonly int Needed;
        public Seat First { get; private set; }
        public Seat Second { get; private set; }
        public int Complete { get; private set; }
        public double TimeLeft { get; private set; }
        public double Elapsed { get; private set; }
        public double Flash { get; private set; }
        public double FreezeLeft { get; private set; }
        public double? Done { get; private set; }
        public Outcome Result { get; private set; }
        public event Action<string> Sound;
        public readonly CraneState Crane = new CraneState();
        public readonly DrumState Drum = new DrumState();
        public readonly DuckState Duck = new DuckState();
        public readonly CakeState Cake = new CakeState();
        int side;
        double Fx { get { return Body.Speed(0,forms[0]); } }
        double Sx { get { return Body.Speed(1,forms[1]); } }
        public Match(Rules rules,string id,uint seed,Body body=null,string left=null,string right=null,
                     bool boss=false,int needed=0,double duration=75)
        {
            this.rules=rules; Board=rules.GetBoard(id); this.boss=boss;
            Body=body??new Body(rules,Board.cycle);
            forms=new []{left??Board.left[0],right??Board.right[0]};
            if (!boss&&Board.Mismatch(forms[0],forms[1])!=-1)throw new ArgumentException("Incompatible forms for "+id);
            if(body==null)for(int i=0;i<2;i++)
                if(forms[i]!="sword"&&forms[i]!="wand")Body.Mutations[i]=forms[i];
            random=new Seeded(seed);
            TimeLeft=duration>0?duration:75; Needed=needed>0?needed:boss?2:3;
            switch (id)
            {
                case "magnetCrane": First=new Seat(380,212);Second=new Seat(515,444);break;
                case "ghostDrum": First=new Seat(253,343);Second=new Seat(708,343);break;
                case "duckParade": First=new Seat(226,395);Second=new Seat(226,225);break;
                case "cakeFlight": First=new Seat(240,392);Second=new Seat(240,209);break;
                default: SetupOriginal(id);break;
            }
            First.LookX=1;Second.LookX=-1;First.LookY=Second.LookY=-.6;
            if(id=="shieldVolley"){First.LookX=0;First.LookY=-1;}
            if(id!="ghostDrum"&&stepNative==null)side=random.Next()<.5?1:-1;
            Layout();
        }
        void Emit(string name) { Sound?.Invoke(name); }
        void Score()
        {
            if(Done.HasValue||Flash>0)return;
            Flash=1.1;
            if(++Complete>=Needed)Done=Elapsed;
            Emit("coopCombo");
        }
        void UpdateClock(double dt,InputFrame p,InputFrame q)
        {
            if(boss)return;
            for(int i=0;i<2;i++)if(!granted[i]&&Body.Has(i,"torso"))granted[i]=freeze[i]=true;
            if(FreezeLeft<=0)
            {
                int i=p.Freeze&&freeze[0]?0:q.Freeze&&freeze[1]?1:TimeLeft<=15?(freeze[0]?0:freeze[1]?1:-1):-1;
                if(i>=0){freeze[i]=false;FreezeLeft=rules.freeze;Emit("spell");}
            }
            double held=Math.Min(FreezeLeft,dt);
            FreezeLeft=Math.Max(0,FreezeLeft-dt);
            TimeLeft=Math.Max(0,TimeLeft-(dt-held));
        }
        public Outcome Tick(double dt,InputFrame p,InputFrame q)
        {
            if(Result!=Outcome.Playing)return Result;
            if(double.IsNaN(dt)||double.IsInfinity(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
            releaseFirst=firstHeld&&!p.Held;releaseSecond=secondHeld&&!q.Held;
            firstHeld=p.Held;secondHeld=q.Held;
            if(Done.HasValue)
            {
                Elapsed+=dt;
                Flash=Math.Max(0,Flash-dt);
                stepNative?.Invoke(dt,default,default,true);
                if(Elapsed-Done.Value>=1.25)Result=Outcome.Won;
                return Result;
            }
            if(!boss)dt=Math.Min(dt,TimeLeft);
            UpdateClock(dt,p,q);Elapsed+=dt;
            if(Flash>0)
            {
                Flash=Math.Max(0,Flash-dt);
                stepNative?.Invoke(dt,p,q,true);
                if(Flash<=0)Layout();
            }
            else if(stepNative!=null)stepNative(dt,p,q,false);
            else switch(Board.id)
            {
                case "magnetCrane":StepCrane(dt,p,q);break;
                case "ghostDrum":StepDrum(dt,p,q);break;
                case "duckParade":StepDuck(dt,p,q);break;
                case "cakeFlight":StepCake(dt,p,q);break;
            }
            if(!Done.HasValue&&!boss&&TimeLeft<=0){Result=Outcome.Lost;Emit("lose");}
            return Result;
        }
        void Layout()
        {
            if(layoutNative!=null){layoutNative();return;}
            int direction=side*(Complete%2==0?1:-1);
            switch(Board.id)
            {
                case "magnetCrane":
                    side=-side;
                    Crane.X=Crane.Home=480+side*(175+random.Next()*65);
                    Crane.Goal=480-side*(133+random.Next()*92);Crane.Y=316;
                    Crane.Carry=Crane.Nest=Crane.Landed=Crane.InRange=Crane.Accept=false;
                    Crane.Drop=null;Crane.FailUntil=0;Crane.Wander=true;Crane.Start=Elapsed;Crane.Tries=0;
                    break;
                case "ghostDrum":
                    Drum.Power=Drum.Swing=Drum.Hit=Drum.Wrong=0;
                    Drum.Travel=rules.tuning.ghostDrum.flight[Math.Min(Complete,2)]+random.Next()*.14;
                    Drum.Flying=Drum.Echo=Drum.OnBeat=false;Drum.Stamp=Elapsed;Drum.Mallet=462;
                    break;
                case "duckParade":
                    Duck.Direction=direction;
                    First.X=Second.X=Duck.Home=Duck.Checkpoint=480-direction*245;
                    Duck.Goal=480+direction*(200+random.Next()*48);
                    Duck.Open=Duck.Dry=false;Duck.Soaked=Duck.Slip=Duck.Whistle=Duck.SafeTime=Duck.Unfurl=Duck.Wind=0;
                    Duck.Start=Elapsed;break;
                case "cakeFlight":
                    Cake.Direction=direction; First.X=480-direction*215;
                    Cake.Goal=480+direction*(148+random.Next()*94);
                    ResetCake();break;
            }
        }

        public sealed class CraneState
        {
            public double X,Y,Home,Goal,FailUntil,Start;
            public double? Drop;
            public bool Carry,Nest,InRange,Accept,Wander,Landed;
            public int Tries;
        }
        void StepCrane(double dt,InputFrame p,InputFrame q)
        {
            var s=Crane; var r=rules.tuning.magnetCrane;
            First.Shift(p.X*((s.Carry?r.carry:r.walk)*Fx)*dt);
            Second.Shift(q.X*(r.nest*Sx)*dt);
            s.InRange=Math.Abs(Second.X-s.Goal)<=r.receive;
            s.Nest=q.Held&&s.InRange;
            if(s.Wander&&!s.Nest)s.X=s.Home+r.roam[Math.Min(2,Complete)]*Math.Sin((Elapsed-s.Start)*2.03);
            if(!s.Drop.HasValue&&Elapsed>=s.FailUntil&&!s.Carry&&p.Held&&Math.Abs(First.X-s.X)<=r.pickup)
            {
                s.Carry=true;s.Wander=false;Emit("formMagnet");
            }
            if(s.Carry)
            {
                s.X=First.X;s.Y=278;
                if(!p.Held){s.Carry=false;s.Drop=Elapsed;Emit("magnetRelease");}
            }
            s.Accept=s.Nest&&Math.Abs(s.X-s.Goal)<=r.receive;
            if(!s.Drop.HasValue)return;
            double f=Math.Min(1,(Elapsed-s.Drop.Value)/r.drop);
            s.Y=278+94*f*f;
            if(f<1)return;
            if(s.Accept){s.Landed=true;Emit("chick");Score();return;}
            s.Tries++;s.Drop=null;s.Y=316;s.FailUntil=Elapsed+.28;s.X=Math.Max(184,Math.Min(776,s.X));
            Emit("forgeMiss");
        }

        public sealed class DrumState
        {
            public double Power,Swing,Travel,Stamp,Mallet,Hit,Wrong;
            public bool Flying,Echo,OnBeat;
        }
        public bool StrikeNow { get { return Drum.Flying&&Math.Abs(Drum.Swing-Drum.Travel)<=rules.tuning.ghostDrum.window; } }
        void StepDrum(double dt,InputFrame p,InputFrame q)
        {
            var s=Drum;var r=rules.tuning.ghostDrum;
            s.Hit=Math.Max(0,s.Hit-dt*3.7);s.Wrong=Math.Max(0,s.Wrong-dt);
            if(!s.Flying)
            {
                if(p.Held)
                {
                    double old=s.Power;
                    s.Power=Math.Min(1,s.Power+dt*Body.Action(0)/r.pull);
                    if(old<r.windup&&s.Power>=r.windup)Emit("soulLatch");
                }
                else if(s.Power>=r.windup)
                {
                    s.Flying=true;s.Swing=dt;s.Stamp=Elapsed-dt;Emit("drumPull");
                }
                else if(s.Power>0)s.Power=0;
                s.Mallet=462-134*s.Power;
            }
            else
            {
                s.Swing=Elapsed-s.Stamp;
                s.Mallet=462-134*s.Power+(156+134*s.Power)*Math.Min(1,s.Swing/s.Travel);
                if(s.Swing>=s.Travel-.49&&s.Swing-dt<s.Travel-.49)Emit("beatCue");
                if(s.Swing>s.Travel+r.window)
                {
                    s.Flying=false;s.Power=0;s.Mallet=462;s.Swing=0;Emit("forgeMiss");
                }
            }
            if(!q.Pressed||s.Hit>0)return;
            s.Hit=1;
            if(StrikeNow)
            {
                s.Echo=true;s.OnBeat=Math.Abs(s.Swing-s.Travel)<.105;Emit("drumBeat");Score();
            }
            else{Emit("forgeMiss");s.Wrong=.25;}
        }

        public sealed class DuckState
        {
            public double Home,Goal,Checkpoint,Start,Slip,Whistle,SafeTime,Wind,Soaked,Unfurl;
            public bool Open,Dry;
            public int Direction;
        }
        void StepDuck(double dt,InputFrame p,InputFrame q)
        {
            var s=Duck;var r=rules.tuning.duckParade;
            s.Slip=Math.Max(0,s.Slip-dt);s.Whistle=Math.Max(0,s.Whistle-dt*3);
            s.Wind=q.Held?r.wind[Math.Min(2,Complete)]*Math.Sin((Elapsed-s.Start)*2.52):0;
            Second.Shift(q.X*(r.shade*Sx)*dt);Second.Shift(s.Wind*dt);
            s.Unfurl=Math.Max(0,Math.Min(1,s.Unfurl+dt*(q.Held?5:-6)));
            if(s.Slip<=0)First.Shift(p.X*(r.walk*Fx)*dt);
            if(q.Held&&!s.Open)Emit("formUmbrella");
            s.Open=q.Held;s.Dry=s.Open&&Math.Abs(First.X-Second.X)<=r.radius;
            if(s.Dry){s.Soaked=0;s.SafeTime+=dt;s.Checkpoint=First.X;}
            else
            {
                s.SafeTime=0;
                if(Math.Abs(First.X-s.Home)>50&&s.Slip<=0)s.Soaked+=dt;
                if(s.Soaked>=r.soak){First.X=s.Checkpoint;s.Soaked=0;s.Slip=.32;Emit("cartHit");}
            }
            bool close=Math.Abs(s.Goal-First.X)<=r.reach;
            if(p.Pressed || p.Held&&close&&s.Dry)
            {
                s.Whistle=1;
                if(close&&s.Dry&&s.SafeTime>=r.dry){Emit("duck");Score();}
            }
        }

        public sealed class CakeState
        {
            public double X,Y,Bake,Air,Goal,Flipped,Lift,OpenTime;
            public bool Flying,Glide,Landed,Reflipped;
            public int Direction;
        }
        void ResetCake()
        {
            var s=Cake;
            s.Bake=s.Air=s.Flipped=s.Lift=s.OpenTime=0;
            s.Flying=s.Glide=s.Landed=s.Reflipped=false;
            s.X=Second.X=First.X;s.Y=329;
        }
        void StepCake(double dt,InputFrame p,InputFrame q)
        {
            var s=Cake;var r=rules.tuning.cakeFlight;
            s.Flipped=Math.Max(0,s.Flipped-dt*2.6);
            if(!s.Flying)
            {
                double old=s.Bake;
                s.Bake+=dt*Body.Action(0);
                if(old<r.ready&&s.Bake>=r.ready)Emit("soulLatch");
                if(s.Bake>r.bake){Emit("forgeMiss");ResetCake();return;}
                if(!p.Pressed||s.Bake<r.ready)return;
                s.Flying=true;s.Flipped=1;Emit("flipCake");
            }
            if(p.Pressed&&s.Air>=r.rescue&&!s.Reflipped&&Math.Abs(s.X-s.Goal)>r.radius)
            {
                s.Lift=r.lift;s.Flipped=1;s.Reflipped=true;Emit("flipCake");
            }
            if(q.Held&&!s.Glide)Emit("formUmbrella");
            s.Glide=q.Held;
            if(s.Glide)s.OpenTime+=dt;
            double flight=r.flight+(s.Bake>=1.2&&s.Bake<=2.1?.25:0);
            if(s.Lift>0)s.Lift=Math.Max(0,s.Lift-dt);
            else s.Air=Math.Min(1,s.Air+dt*(s.Glide?r.glide:1)/flight);
            Second.Shift(q.X*(r.wind*Sx)*dt);
            s.X=Second.X;s.Y=329+35*s.Air;
            if(s.Air<1)return;
            if(Math.Abs(s.X-s.Goal)<=r.radius&&s.OpenTime>=r.cushion){s.Landed=true;Emit("rhythmHit");Score();}
            else{Emit("forgeMiss");ResetCake();}
        }
    }
}
