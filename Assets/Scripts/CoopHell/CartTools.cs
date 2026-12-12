using System;
using System.Collections.Generic;

namespace CoopHell
{
    public sealed partial class CartRoom
    {
        // Form profiles map to the same twelve active forms and the legacy
        // equipment that can be rolled by the witch between trials.
        double Melee(string f)
        {
            return tune.Melee+1.5+(f=="magnet"?1.9:f=="pan"?.85:f=="pickaxe"?1.6:
                f=="hammer"?.8:f=="rope"?3:f=="shield"?.7:f=="barrel"?2.4:0);
        }
        double Range(string f)
        {
            double extra=f=="rope"||f=="key"?3:f=="torch"?-10:f=="bucket"||f=="lantern"?1:f=="crystal"?2:0;
            double scale=!Wears(1,f)?1:f=="bucket"?.70:f=="lantern"||f=="bellows"?.75:1;
            return (tune.Reach+(Trial?1:0)+extra*.5)*scale;
        }
        static double Width(string f)
        {
            switch(f)
            {
                case "magnet":return .74;
                case "drum":return .83;
                case "pan":return .77;
                case "umbrella":return .73;
                case "hammer":return 1.08;
                case "rope":return 1.13;
                case "shield":case "bellows":return .78;
                case "bucket":return .84;
                case "key":return .28;
                default:return .49;
            }
        }
        static double ProjectileSpeed(string f)
        {return f=="drum"?1.23:f=="umbrella"||f=="bellows"?1.1:f=="torch"?1.34:f=="bucket"?.78:f=="key"?5:1;}
        double Cooldown(int i)
        {
            string f=Forms[i];
            double time=f=="hammer"?.65:f=="lantern"?1.12:f=="crystal"?.46:f=="barrel"?.85:.21;
            return Math.Max(time,Wears(i,"rope")?.80:Wears(i,"bucket")?.90:0)*(1/Body.Action(i));
        }
        bool Smashes(string form){return form=="pickaxe"||form=="hammer"||form=="barrel"&&Wears(0,"barrel");}
        bool Matches(RailHazard h,int i){return h.Owner<0||h.Owner==i||i==1&&h.SnaredUntil>Elapsed;}
        bool InLight(RailHazard h,double lane)
        {
            return h.Attackable&&h.Ahead>=-.12&&h.Ahead<=Range("lantern")&&Math.Abs(h.Lane-lane)<=.40+Math.Max(0,h.Ahead)*.095;
        }
        bool Aligned(RailHazard h,string f)
        {
            if(h.Type!=Obstacle.Rock)return Math.Abs(h.Lane-Lane)<=Width(f);
            for(int j=0;j<3;j++)if(h.Covers(j)&&Math.Abs(j-Lane)<=Width(f))return true;
            return false;
        }
        double Extra(RailHazard h){return h.DouseUntil>Elapsed?2.4:0;}
        bool Reachable(RailHazard h,string f)
        {return !h.Resolved&&Aligned(h,f)&&h.Ahead<=Melee(f)+Extra(h)&&h.Ahead>=-.12;}
        public RailHazard Target(int seat)
        {
            string form=Forms[seat];
            RailHazard best=null,missile=null;
            foreach(var h in Hazards)
            {
                if(!h.Armed)continue;
                if(seat==0)
                {
                    if(!(h.Creature&&Matches(h,0)&&h.SnaredUntil<=Elapsed||h.Type==Obstacle.Rock&&Smashes(form))||
                        h.Ahead>MeleeRange+Extra(h)+(Speed+Chase)*.18||!Aligned(h,form))continue;
                }
                else if(form=="lantern")
                {
                    if(!Matches(h,1)||!InLight(h,Lane))continue;
                }
                else
                {
                    if(Math.Abs(h.Lane-Lane)>Math.Max(.60,Width(form)))continue;
                    if(h.Type==Obstacle.Bolt&&(missile==null||h.Ahead<missile.Ahead))missile=h;
                    if(!h.Attackable||!Matches(h,1))continue;
                }
                if(best==null||h.Ahead<best.Ahead)best=h;
            }
            return missile??best;
        }
        void Mark(RailHazard h,string f)
        {
            h.TagUntil=Elapsed+5;h.TagForm=f;
            h.BurnUntil=f=="torch"?Elapsed+5:0;h.DouseUntil=f=="bucket"?Elapsed+5:0;
        }
        void Impact(RailHazard h,int seat,string f)
        {
            if(!Matches(h,seat)||h.Resolved)return;
            h.Pending=false;Emit("impact",seat);
            bool cooled=h.Overheated&&seat==1&&f=="bucket";
            if(cooled)h.Overheated=false;
            if(seat==0&&f=="rope"&&Wears(0,"rope")&&h.Creature&&!h.Dual&&!h.Snared)
            {
                h.Snared=true;h.SnaredUntil=Elapsed+2.4;h.SnareAhead=Math.Max(1.65,h.At-Distance);
                Mark(h,"rope");Emit("snare",seat);return;
            }
            if(h.Type==Obstacle.Rock||h.Type==Obstacle.Bolt)
            {
                h.State=RailState.Broken;h.Armed=false;
                if(h.Type==Obstacle.Rock){Emit("rockBreak",seat);Gain();}
                else
                {
                    Emit("intercept",seat);
                    if(f=="key"){Gain(1.65,2.6);Emit("keyUnlock",seat);}
                }
                return;
            }
            if(f=="bellows")h.At+=1.25;
            if(h.Dual)
            {
                if(seat==1&&f!="lantern")Mark(h,f);
                h.Index++;Emit("teamHit",seat);
                if(h.Index<h.Steps){h.Windup=0;h.At+=.8;return;}
            }
            bool bonus=cooled||seat==1&&h.SnaredUntil>Elapsed;
            h.State=RailState.Broken;h.Armed=false;h.SnaredUntil=0;
            if(f=="barrel")h.At+=1.25;
            Emit("break",seat);Gain((bonus?2:1)*1.35);
            if(!bonus&&!h.Dual)return;
            bool steam=h.Dual?h.DouseUntil>Elapsed:cooled;
            bool ignition=h.BurnUntil>Elapsed;
            bool critical=!steam&&!ignition&&h.ExposedUntil>Elapsed;
            bool shatter=h.TagUntil>Elapsed&&h.TagForm!="rope"&&f=="pickaxe"&&!steam&&!ignition;
            Gain(critical?1.35:shatter?1.15:.95,2.6);
            Emit(steam?"quenchSteam":"coopCombo",seat);
        }
        void Attack()
        {
            for(int i=0;i<2;i++)
            {
                if(!Motors[i].Action||cooldown[i]>0||blocked[i])continue;
                string phase=Combat[i]?.Phase;
                if(phase=="windup"||phase=="beam"||phase=="flight")continue;
                var h=Target(i);if(h==null&&FindPit()!=null)continue;
                string f=Forms[i];cooldown[i]=Cooldown(i);
                var a=Combat[i]=new Motion{Form=f,Target=h,FromLane=Lane,ToLane=h?.Lane??Lane,Lane=Lane};
                if(h!=null&&!h.Creature)h.Pending=true;
                if(i==0)
                {
                    a.Duration=.51;a.Phase="windup";Emit("swing",i);
                    if(f=="barrel"){ram=.55;Emit("barrelRam",i);}
                    if(Wears(0,"barrel"))Emit("shockwave",i);
                }
                else if(f=="lantern")
                {
                    a.FromAt=a.At=Distance+.66;a.ToAt=Distance+SpellRange;
                    a.Duration=.82;a.Phase="beam";
                    Emit("shot",i);Emit("formLantern",i);Emit("lanternBeam",i);
                }
                else
                {
                    a.FromAt=a.At=Distance+(h==null?.66:Math.Min(.66,h.Ahead*.40));
                    a.ToAt=h?.At??Distance+SpellRange;
                    double closing=h?.Type==Obstacle.Bolt?BoltSpeed:h!=null&&h.Creature?Chase:0;
                    a.Duration=Math.Max(f=="key"?.018:.10,(a.ToAt-a.FromAt)/(34*ProjectileSpeed(f)+closing))*(1/Body.Action(1));
                    a.Phase="flight";Emit("shot",i);
                    if(f=="hammer"||f=="key"||f=="crystal")Emit(FormTools.Sound(f),i);
                    if(f=="barrel"){ram=.55;Emit("barrelRam",i);}
                }
            }
        }
        readonly List<RailHazard> hits=new List<RailHazard>(4),others=new List<RailHazard>(8);
        void Swipe(Motion a)
        {
            var h=a.Target;string f=a.Form;
            bool valid=h!=null&&(h.Attackable||h.Type==Obstacle.Rock&&Smashes(f)&&!h.Resolved);
            hits.Clear();
            if(f=="hammer")
            {
                RailHazard rock=null;
                foreach(var item in Hazards)
                {
                    if(rock==null&&item.Type==Obstacle.Rock&&Reachable(item,f))rock=item;
                    if(hits.Count<2&&item.Creature&&Matches(item,0)&&item.Attackable&&Reachable(item,f))hits.Add(item);
                }
                if(rock!=null)hits.Insert(0,rock);
                if(hits.Count==0&&valid&&a.Age<.44)return;
                if(h!=null)h.Pending=false;
                a.Phase=hits.Count>0?"strike":"miss";Emit("formHammer",0);
                foreach(var item in hits)Impact(item,0,f);
                if(hits.Count>0)Gain(1.85,2.6);
                return;
            }
            bool splash=f=="barrel"||f=="bucket";
            if(splash)foreach(var item in Hazards)if(item.Type==Obstacle.Bolt&&Reachable(item,f))hits.Add(item);
            if(valid&&Reachable(h,f))
            {
                a.Phase="strike";
                RailHazard next=null;
                if(splash||f=="torch")foreach(var item in Hazards)
                {
                    if(item==h||!item.Creature||!Matches(item,0)||!item.Attackable||item.Ahead<-.12)continue;
                    if(f=="barrel"?item.Lane==h.Lane&&item.Ahead>=h.Ahead-2&&item.Ahead-h.Ahead<=7:
                        item.Ahead<=Melee(f)&&Math.Abs(item.Lane-Lane)<=Width(f)){next=item;break;}
                }
                Impact(h,0,f);if(next!=null)Impact(next,0,f);
            }
            else if(hits.Count!=0||!valid||a.Age>=.44)
            {
                if(h!=null)h.Pending=false;
                a.Phase=hits.Count!=0?"strike":"miss";
            }
            foreach(var item in hits)Impact(item,0,f);
        }
        void Flight(Motion a)
        {
            var h=a.Target;string f=a.Form;
            if(h!=null)a.ToAt=h.At;
            double t=Math.Min(1,a.Age/a.Duration);
            a.At=a.FromAt+(a.ToAt-a.FromAt)*t;
            a.Lane=a.FromLane+(a.ToLane-a.FromLane)*t;
            if(t<1)return;
            if(h!=null)h.Pending=false;
            hits.Clear();others.Clear();
            if(h!=null&&h.Attackable&&Matches(h,1))hits.Add(h);
            if(f=="crystal"&&hits.Count>0)
            {
                while(hits.Count<3)
                {
                    var origin=hits[hits.Count-1];RailHazard next=null;double best=double.PositiveInfinity;
                    foreach(var v in Hazards)if(v.Attackable&&Matches(v,1)&&v.Ahead>=-.12&&v.At<=a.FromAt+Range(f)&&!hits.Contains(v))
                    {
                        double x=(v.Lane-origin.Lane)*3,y=v.At-origin.At,d=x*x+y*y;
                        if(d<best){best=d;next=v;}
                    }
                    if(next==null)break;
                    hits.Add(next);Emit("prismBounce",1);
                }
            }
            else if(f=="torch"||f=="bucket")
            {
                others.AddRange(hits);hits.Clear();
                foreach(var v in Hazards)if(v!=h&&v.Attackable&&Matches(v,1)&&v.At>=a.FromAt-.12&&v.At<=a.FromAt+Range(f)&&
                    Math.Abs(v.Lane-a.ToLane)<=1&&Math.Abs(v.At-a.ToAt)<=7)others.Add(v);
                foreach(var v in others)if((f!="bucket"||v.Type!=Obstacle.Bolt)&&hits.Count<2)hits.Add(v);
                if(f=="bucket")foreach(var v in others)if(v.Type==Obstacle.Bolt)hits.Add(v);
            }
            a.Phase=hits.Count>0?"impact":"miss";
            foreach(var v in hits)Impact(v,1,f);
        }
        void StepAttacks(double dt)
        {
            var swipe=Combat[0];var shot=Combat[1];
            if(swipe!=null)
            {
                swipe.Age+=dt;
                if(swipe.Phase=="windup"&&swipe.Age>=(swipe.Form=="hammer"?.16:.080)*(1/Body.Action(0)))Swipe(swipe);
                if(swipe.Age>=swipe.Duration&&!(swipe.Phase=="jump"&&swipe.Target==Pit))Combat[0]=null;
            }
            if(shot==null)return;
            shot.Age+=dt;
            if(shot.Phase=="beam")
            {
                double step=Math.Min(dt,Math.Max(0,shot.Duration-shot.Age+dt));
                foreach(var v in Hazards)
                {
                    ulong bit=1ul<<v.Id;
                    if((shot.lit&bit)!=0||!Matches(v,1)||!InLight(v,shot.FromLane))continue;
                    if(v.ExposedUntil<=Elapsed)v.Light=0;
                    v.ExposedUntil=Elapsed+2.6;v.Light+=step;
                    if(v.Light>=.36){shot.lit|=bit;Impact(v,1,"lantern");}
                }
                if(shot.Age>=shot.Duration)Combat[1]=null;
                return;
            }
            if(shot.Phase=="flight")Flight(shot);
            if(shot.Phase!="flight"&&shot.Age-shot.Duration>=.24)Combat[1]=null;
        }
    }
}
