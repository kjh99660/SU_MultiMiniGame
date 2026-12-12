using System;

namespace CoopHell
{
    // Presentation can drive two keys, two pads, or two touch regions. The
    // match timer does not start until the lock has actually opened.
    public sealed class ReadyGate
    {
        readonly GateTiming timing;
        public readonly double[] Fill=new double[2];
        public bool Unlocked {get;private set;}
        public bool Open {get;private set;}
        public event Action<string> Sound;
        double release;
        public ReadyGate(Rules rules){timing=rules.gateTiming;}
        void Charge(int seat,double dt,bool held)
        {
            double was=Fill[seat];
            Fill[seat]=held?Math.Min(1,was+dt/timing.fill):Math.Max(0,was-dt/timing.drain);
            if(was<1&&Fill[seat]>=1)Sound?.Invoke("confirm");
        }
        public bool Tick(double dt,InputFrame a,InputFrame b,bool reduced=false)
        {
            if(Open)return true;
            if(Unlocked)
            {
                release-=dt;
                return Open=release<0;
            }
            Charge(0,dt,a.Held||a.Pressed);Charge(1,dt,b.Held||b.Pressed);
            if(Fill[0]<1||Fill[1]<1)return false;
            Unlocked=true;release=timing.release;
            Sound?.Invoke("pinLock");
            return Open=reduced;
        }
    }

    public enum JourneyPhase { Play, Reward, Continue, Retry, Normal, Restored, Over, PracticeEnd }

    // Optional scene-independent application layer. A host owns input, rendering, pauses,
    // persistence of records and when to leave each result screen.
    public sealed class Expedition
    {
        readonly Rules rules;
        readonly Func<double> random;
        public readonly Story Story;
        public readonly Endless Endless;
        public readonly bool Practice;
        public event Action<string> Sound;
        public Body Body {get;private set;}
        public uint RoomSeed {get;private set;}
        public JourneyPhase Phase {get;private set;}
        public Outcome Result {get;private set;}
        public int Gate {get;private set;}
        public BossRoom Boss {get;private set;}
        public CartRoom Cart {get;private set;}
        public ClassicRoom Classic {get;private set;}
        public Match Branch {get;private set;}
        public CartRoom ActiveCart {get{return Boss==null?Cart:Boss.Current.Cart;}}
        public ClassicRoom ActiveClassic {get{return Boss==null?Classic:Boss.Current.Classic;}}
        public Match ActiveBranch {get{return Boss==null?Branch:Boss.Current.Branch;}}
        public string[] Lost {get;private set;}
        public Mutation Changed {get;private set;}
        public bool Assisted {get;private set;}
        public double TimeLeft {get{return Boss?.TimeLeft??Cart?.TimeLeft??Classic?.TimeLeft??Branch.TimeLeft;}}
        public int Needed {get{return Boss!=null?Boss.Needed*3:Cart?.Needed??Classic?.Needed??Branch.Needed;}}
        public int Complete {get{return Boss?.Total??Cart?.Complete??Classic?.Complete??Branch.Complete;}}
        public string Form(int seat){return Boss!=null?Boss.Forms[seat]:Body.Form(seat);}
        public Expedition(Rules rules,uint seed,Func<double> endlessDraw=null,int bestWins=0,int bestScore=0)
        {
            this.rules=rules;
            if(endlessDraw==null)Story=new Story(rules,seed);
            else
            {
                Body=new Body(rules);random=endlessDraw;
                Endless=new Endless(rules,random,bestWins,bestScore);
            }
            Mount();
        }
        // Classic drills can be entered directly with the default pair. A boss drill
        // can additionally rehearse any two branch boards (slots 1 and 2).
        public Expedition(Rules rules,uint seed,int gate,string[] branches=null)
        {
            if(gate<0||gate>3)throw new ArgumentOutOfRangeException(nameof(gate));
            this.rules=rules;Practice=true;Body=new Body(rules);Gate=gate;RoomSeed=seed;
            MakeRoom(null,branches,0,0);
        }
        void Emit(string id){Sound?.Invoke(id);}
        void Mount()
        {
            Gate=0;Boss=null;Branch=null;Cart=null;Classic=null;Lost=null;Changed=null;
            Result=Outcome.Playing;Phase=JourneyPhase.Play;
            if(Story!=null)
            {
                Body=Story.Body;Gate=Story.Stage;RoomSeed=Story.StageSeed;
                MakeRoom(Body.Branch(Gate),Story.Played,0,0);
            }
            else
            {
                var round=Endless.Next();
                RoomSeed=(uint)(random()*4294967296.0);Gate=round.stage;
                for(int i=0;i<2;i++)
                {
                    string f=round.forms[i];Body.Mutations[i]=f=="sword"||f=="wand"?null:f;
                }
                MakeRoom(round.branch,round.bossBranches,round.duration,round.needed);
            }
        }
        void MakeRoom(string id,string[] sectors,int duration,int need)
        {
            if(Gate==3)
            {
                Boss=new BossRoom(rules,RoomSeed,Body,sectors,endless:Endless!=null,duration:duration);
                Boss.Sound+=Emit;
            }
            else if(id!=null)
            {
                Branch=new Match(rules,id,RoomSeed,Body,Body.Form(0),Body.Form(1),needed:need,duration:duration);
                Branch.Sound+=Emit;
            }
            else if(Gate==0)
            {
                Cart=new CartRoom(rules,RoomSeed,Body,needed:need,endless:Endless!=null,duration:duration);
                Cart.Sound+=Emit;
            }
            else
            {
                double seconds=duration>0?duration:60;
                if(Gate==1)Classic=new ForgeRoom(rules,RoomSeed,Body,needed:need,duration:seconds);
                else Classic=new PrisonRoom(rules,RoomSeed,Body,needed:need,duration:seconds);
                Classic.Sound+=Emit;
            }
        }
        public void Release()
        {
            ActiveCart?.ReleaseInputs();ActiveClassic?.ReleaseInputs();ActiveBranch?.ReleaseInputs();
        }
        public JourneyPhase Tick(double dt,InputFrame a,InputFrame b,bool assisted=false)
        {
            if(Phase!=JourneyPhase.Play)return Phase;
            Assisted|=assisted;
            if(Boss!=null)
            {
                Result=Boss.Tick(dt,a,b);
                if(Boss.Phase==BattlePhase.Reward)
                {
                    Phase=JourneyPhase.Reward;
                    if(Body.Restored)Claim(null,null);
                    return Phase;
                }
            }
            else if(Cart!=null)Result=Cart.Tick(dt,a,b);
            else if(Classic!=null)Result=Classic.Tick(dt,a,b);
            else Result=Branch.Tick(dt,a,b);
            if(Result==Outcome.Playing)return Phase;
            if(Practice)return Phase=JourneyPhase.PracticeEnd;
            bool won=Result==Outcome.Won;
            if(Endless!=null)
            {
                Lost=Endless.Finish(won,Body,Assisted);
                return Phase=Endless.Over?JourneyPhase.Over:won&&!Body.Restored?JourneyPhase.Reward:JourneyPhase.Continue;
            }
            if(Boss!=null)return Phase=!won?JourneyPhase.Retry:
                Boss.Restored?JourneyPhase.Restored:JourneyPhase.Normal;
            if(won&&!Body.Restored)return Phase=JourneyPhase.Reward;
            Changed=Story.FinishGate(won);
            return Phase=JourneyPhase.Continue;
        }
        bool CanClaim(int i,string id)
        {
            return Body.Full(i)?id==null:id!=null&&!Body.Has(i,id)&&Array.Exists(rules.parts,p=>p.id==id);
        }
        public bool Claim(string a,string b)
        {
            if(Phase!=JourneyPhase.Reward||!CanClaim(0,a)||!CanClaim(1,b))return false;
            if(Boss!=null&&Endless==null)
            {
                double time=Story!=null?Story.SealReward(a,b):(Body.Full(0)?5:0)+(Body.Full(1)?5:0);
                if(Story==null){Body.Grant(0,a);Body.Grant(1,b);}
                Boss.Resume(time);Phase=JourneyPhase.Play;
            }
            else
            {
                if(Story!=null)Story.FinishGate(true,a,b);
                else {Body.Grant(0,a);Body.Grant(1,b);}
                Phase=JourneyPhase.Continue;
            }
            return true;
        }
        public bool Advance()
        {
            if(Phase==JourneyPhase.Retry)Story.RetryBoss();
            else if(Phase!=JourneyPhase.Continue)return false;
            Mount();return true;
        }
    }
}
