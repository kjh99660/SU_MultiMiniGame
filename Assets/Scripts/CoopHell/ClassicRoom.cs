using System;

namespace CoopHell
{
    // Classic rooms draw from a raw xorshift stream, shared across the three
    // rotating platforms. Branch games apply an additional hash in Seeded.
    public sealed class RoomRandom
    {
        uint word;
        public RoomRandom(uint seed, uint zero=0x83a17u) { word=seed==0?zero:seed; }
        public double Next()
        {
            unchecked { word^=word<<13; word^=word>>17; word^=word<<5; }
            return word / 4294967296.0;
        }
        public int Index(int count)
        {
            if (count<=0) throw new ArgumentOutOfRangeException(nameof(count));
            return (int)(Next()*count);
        }
    }
    public struct FloorPoint
    {
        public double X,Y;
        public FloorPoint(double x,double y){ X=x;Y=y; }
        public double Length { get { return Math.Sqrt(X*X+Y*Y); } }
        public double Distance(FloorPoint point,double depth=1)
        {
            double x=X-point.X,y=(Y-point.Y)*depth;
            return Math.Sqrt(x*x+y*y);
        }
        public static FloorPoint operator +(FloorPoint a,FloorPoint b) { return new FloorPoint(a.X+b.X,a.Y+b.Y); }
        public static FloorPoint operator -(FloorPoint a,FloorPoint b) { return new FloorPoint(a.X-b.X,a.Y-b.Y); }
        public static FloorPoint operator *(FloorPoint a,double scale) { return new FloorPoint(a.X*scale,a.Y*scale); }
        public static FloorPoint Polar(double angle,double distance)
        { return new FloorPoint(Math.Cos(angle)*distance,Math.Sin(angle)*distance); }
        public static double Clamp(double value,double lo,double hi) { return Math.Max(lo,Math.Min(hi,value)); }
        public FloorPoint Bounded(double x0,double x1,double y0,double y1)
        { return new FloorPoint(Clamp(X,x0,x1),Clamp(Y,y0,y1)); }
    }
    public sealed class FreezeClock
    {
        readonly bool[] granted=new bool[2];
        public readonly int[] Charges=new int[2];
        public double Remaining {get;private set;}
        public int Owner {get;private set;}=-1;
        public bool Started {get;private set;}
        readonly double seconds,threshold;
        public FreezeClock(Rules rules,double autoAt=15) { seconds=rules.freeze;threshold=autoAt; }
        public void Grant(Body body)
        {
            for(int i=0;i<2;i++)if(!granted[i]&&body.Has(i,"torso")) {granted[i]=true;Charges[i]++;}
        }
        public double Step(double wall,double left,bool first,bool second,bool active=true)
        {
            Started=false;
            if(active&&Owner<0)
            {
                int index=first&&Charges[0]>0?0:second&&Charges[1]>0?1:
                    left<=threshold ? (Charges[0]>0?0:Charges[1]>0?1:-1) : -1;
                if(index>=0){Owner=index;Remaining=seconds;Charges[index]--;Started=true;}
            }
            double held=Math.Min(wall,Remaining);
            Remaining=Math.Max(0,Remaining-wall);
            if(Remaining==0)Owner=-1;
            return held;
        }
    }
    public enum Gesture { Tap, Hold, Charge }
    public static class FormTools
    {
        public static string Family(string id)
        {
            switch(id)
            {
                case "anvil":return "shield";
                case "cart":return "barrel";
                case "tongs":case "chain":return "rope";
                default:return id;
            }
        }
        public static Gesture Use(string id)
        {
            switch(Family(id))
            {
                case "pickaxe":case "crystal":return Gesture.Charge;
                case "shield":case "lantern":case "torch":case "bellows":case "magnet":case "umbrella":return Gesture.Hold;
                default:return Gesture.Tap;
            }
        }
        public static string Sound(string id)
        {
            string f=Family(id);return "form"+char.ToUpperInvariant(f[0])+f.Substring(1);
        }
    }
    public struct Motor
    {
        public bool Held,Released,Action;
        public double Age;
        public bool Charged {get{return Age+2.220446049250313e-16>=.25;}}
        public void Update(double dt,InputFrame input,Gesture use)
        {
            Released=Held&&!input.Held;
            Action=use==Gesture.Charge?Released&&Charged:use==Gesture.Hold?input.Held:input.Pressed;
            Held=input.Held;
            Age=Held?Age+dt:0;
        }
    }
    public abstract class ClassicRoom
    {
        protected readonly Rules rules;
        protected readonly RoomRandom random;
        public readonly bool Boss;
        public readonly int Needed;
        public readonly double Duration;
        public readonly Body Body;
        public readonly string[] Forms=new string[2];
        public readonly Motor[] Motors=new Motor[2];
        public readonly FloorPoint[] Players=new FloorPoint[2], Drift=new FloorPoint[2];
        public readonly bool[] Moving=new bool[2];
        protected readonly InputFrame[] Keys=new InputFrame[2];
        protected readonly string[] Id=new string[2];
        public readonly FreezeClock Freeze;
        public event Action<string> Sound;
        public int Complete {get;protected set;}
        public double TimeLeft {get;protected set;}
        public double Elapsed {get;protected set;}
        public double Flash {get;protected set;}
        public Outcome Result {get;protected set;}
        double frozen;
        protected ClassicRoom(Rules rules,RoomRandom rng,Body body,string left,string right,bool boss,int needed,double duration)
        {
            this.rules=rules;Body=body??new Body(rules);random=rng;Boss=boss;
            Needed=needed>0?needed:boss?2:3;Duration=TimeLeft=duration;
            Forms[0]=left??Body.Form(0);Forms[1]=right??Body.Form(1);
            for(int i=0;i<2;i++)Id[i]=FormTools.Family(Forms[i]);
            if(!boss){Freeze=new FreezeClock(rules);Freeze.Grant(Body);}
        }
        public void SetForm(int seat,string form)
        {
            if(form==Forms[seat])return;
            Forms[seat]=form;Id[seat]=FormTools.Family(form);Motors[seat]=default;
            OnChange(seat);
        }
        public void ReleaseInputs(){ Motors[0]=Motors[1]=default; }
        protected virtual void OnChange(int i){}
        protected void Emit(string name){ Sound?.Invoke(name); }
        protected bool Wears(int i,string id){return Body.Mutations[i]==id && Forms[i]==id;}
        protected static double Bound(double v,double lo=0,double hi=1){return FloorPoint.Clamp(v,lo,hi);}
        protected FloorPoint Stick(int i,double dt)
        {
            var want=new FloorPoint(Keys[i].X,Keys[i].Y);
            if(!Wears(i,"barrel"))return want;
            var v=Drift[i]+(want-Drift[i])*Math.Min(1,dt*4);
            return Drift[i]=v.Length<.03?default:v;
        }
        protected double Approach(int i,FloorPoint stick,FloorPoint target,double radius,double depth=1)
        {
            if(stick.Length<.72)return 1;
            double d=Players[i].Distance(target,depth)/radius;
            return d>=1.2?1:.36+.64*Bound((d-.76)/.44);
        }
        public virtual Outcome Tick(double dt,InputFrame first,InputFrame second)
        {
            if(Result!=Outcome.Playing||dt<=0)return Result;
            Elapsed+=dt;Keys[0]=first;Keys[1]=second;
            for(int i=0;i<2;i++)Motors[i].Update(dt,Keys[i],FormTools.Use(Id[i]));
            if(Complete>=Needed)
            {
                Flash=Math.Max(0,Flash-dt);
                if(Flash==0||Boss)Result=Outcome.Won;
                return Result;
            }
            if(Freeze!=null)
            {
                Freeze.Grant(Body);frozen+=Freeze.Step(dt,TimeLeft,first.Freeze,second.Freeze);
                if(Freeze.Started)Emit("spell");
            }
            TimeLeft=Math.Max(0,Duration-(Elapsed-frozen));
            if(!Boss&&Elapsed-frozen>Duration)return Result=Outcome.Lost;
            Advance(dt);
            if(Boss&&Complete>=Needed)Result=Outcome.Won;
            return Result;
        }
        protected abstract void Advance(double dt);
    }
}
