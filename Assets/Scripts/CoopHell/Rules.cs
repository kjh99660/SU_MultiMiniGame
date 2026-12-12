// Pure C#; the web exporter provides rules.json. No scene, clock, GUI or storage dependencies.
using System;
using System.Collections.Generic;

namespace CoopHell
{
    [Serializable] public sealed class Route { public string label, first, second; }
    [Serializable] public sealed class Part { public string id, name, shortName, icon, summary; }
    [Serializable] public sealed class GateTiming { public double fill,drain,release; }
    [Serializable] public sealed class Socket { public string id; public float[] m; }
    [Serializable] public sealed class BodyPose
    {
        public string form;
        public int player;
        public bool torso,boots,boarded;
        public float[] tip;
        public Socket[] sockets;
        public Socket Get(string id)
        {
            foreach(var s in sockets)if(s.id==id)return s;
            throw new ArgumentException("Unknown " + form + " socket " + id);
        }
    }
    [Serializable] public sealed class Mutation { public int seat; public string id, name, penalty, twist, badge, keyCue, action, demoLine; }
    [Serializable] public sealed class Roles { public string left, right; public string[] keys; }
    [Serializable] public sealed class Board
    {
        public string id, title, route, objective;
        public int stage, cycle, primary;
        public string[] left, right;
        public Roles[] roles;

        public int Mismatch(string first, string second)
        {
            bool a = Array.IndexOf(left, first) < 0, b = Array.IndexOf(right, second) < 0;
            return a && b ? primary : a ? 0 : b ? 1 : -1;
        }
        public string[] Keys(string a, string b)
        {
            foreach (var row in roles) if (a == row.left && b == row.right) return row.keys;
            throw new ArgumentException("Unsupported pair " + a + " / " + b + " for " + id);
        }
    }
    [Serializable] public sealed class CraneTuning { public double pickup, receive, drop, carry, walk, nest; public double[] roam; }
    [Serializable] public sealed class DrumTuning { public double pull, windup, window; public double[] flight; }
    [Serializable] public sealed class DuckTuning { public double radius, reach, walk, shade, dry, soak; public double[] wind; }
    [Serializable] public sealed class CakeTuning { public double ready, bake, flight, glide, wind, radius, cushion, lift, rescue; }
    [Serializable] public sealed class Tuning
    {
        public CraneTuning magnetCrane;
        public DrumTuning ghostDrum;
        public DuckTuning duckParade;
        public CakeTuning cakeFlight;
    }
    [Serializable] public sealed class WitchRemark { public string id, line; }
    [Serializable] public sealed class WitchLines
    {
        public string[] fail, curse, restore, turn;
        public WitchRemark[] taunts;
        public string Tease(string form)
        {
            foreach(var taunt in taunts)if(taunt.id==form)return taunt.line;
            return fail[1];
        }
    }
    [Serializable] public sealed class Timeline
    {
        public double cast, impact, roulette, @lock, bind, duration, approach, align, touch, dock, recoil, pose, grip, tear, fly, grab, attack, launch, swap;
        public double[] lines;
    }
    // Cut times are in milliseconds. The in-game motion timelines above use seconds.
    [Serializable] public sealed class WordBeat
    {
        public string word;
        public int at, hold;
        public double pitch;
        public bool accent;
    }
    [Serializable] public sealed class ShotSignal
    {
        public int at;
        public string sound;
    }
    [Serializable] public sealed class Shot
    {
        public string id, scene, who, role, art, set, line, alt, title, subtitle;
        public int dwell, delay, fadeOut, hit, collected;
        public WordBeat[] beats;
        public ShotSignal[] signals;
    }
    [Serializable] public sealed class SpellTiming { public int charge, fire, impact, spawn, awaken, settled; }
    [Serializable] public sealed class Storyboard
    {
        public Shot[] introShots, outroShots, restoredShots;
        public Shot encore;
        public SpellTiming spellTiming;
        public string clearedThrone;
        public int titleFade;
    }
    [Serializable] public sealed class Coordinates { public double originX, originY, pixelsPerUnit; }
    [Serializable] public sealed class Rules
    {
        public int schema;
        public Route[] cycles;
        public Mutation[] mutations;
        public Part[] parts;
        public BodyPose[] poses;
        public BodyPose GetPose(string form,bool torso,bool boots,bool boarded)
        {
            if(poses!=null)foreach(var p in poses)
                if(p.form==form&&p.torso==torso&&p.boots==boots&&p.boarded==boarded)return p;
            throw new ArgumentException("Missing body pose for "+form+". Regenerate rules.json");
        }
        public Board[] boards;
        public double actionBonus, walkBonus, dodgeBonus, freeze;
        public GateTiming gateTiming;
        public Timeline transform, combine, tear, failure, trueFinale, victory, fixTiming;
        public WitchLines chatter;
        public Storyboard storyboard;
        public Tuning tuning;
        public Coordinates coordinates;
        public string[] expressions, classic;

        public Board GetBoard(string id)
        {
            foreach (var board in boards) if (board.id == id) return board;
            throw new ArgumentException("Missing board: " + id);
        }
        public Mutation GetMutation(string id)
        {
            foreach (var m in mutations) if (m.id == id) return m;
            throw new ArgumentException("Missing form: " + id);
        }
        public void Validate()
        {
            if (schema != 2 || boards == null || cycles == null || tuning == null || parts == null)
                throw new ArgumentException("Run export-unity.cjs to regenerate rules.json");
            if (gateTiming==null||gateTiming.fill<=0||gateTiming.drain<=0||gateTiming.release<0)
                throw new ArgumentException("Invalid gate timing. Regenerate rules.json");
            if (victory==null || fixTiming==null || chatter?.taunts==null || storyboard?.introShots == null || storyboard.outroShots == null || storyboard.restoredShots == null ||
                storyboard.spellTiming == null || storyboard.encore == null)
                throw new ArgumentException("Missing cutscene data. Regenerate rules.json");
            foreach (var reel in new[] {storyboard.introShots, storyboard.outroShots, storyboard.restoredShots})
                foreach (var s in reel)
                    if (string.IsNullOrEmpty(s.id) || s.hit > s.dwell || s.delay > s.dwell ||
                        (string.IsNullOrEmpty(s.title) && (s.dwell <= 0 || string.IsNullOrEmpty(s.line) || string.IsNullOrEmpty(s.who))))
                        throw new ArgumentException("Incomplete story shot " + s.id);
            if(poses==null||mutations==null||poses.Length!=(mutations.Length+2)*8)
                throw new ArgumentException("Regenerate rules.json to include the character sockets");
            var allForms=new List<string>{"sword","wand"};
            foreach(var morph in mutations)allForms.Add(morph.id);
            foreach(var id in allForms)for(int flags=0;flags<8;flags++)
            {
                var pose=GetPose(id,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0);
                int seat=id=="sword"?0:id=="wand"?1:GetMutation(id).seat;
                if(pose.player!=seat||pose.sockets==null||pose.sockets.Length!=parts.Length+1||pose.tip?.Length!=3)
                    throw new ArgumentException("Invalid pose for "+id);
                foreach(var part in parts)pose.Get(part.id);
                pose.Get("head");
                foreach(var socket in pose.sockets)
                {
                    if(socket.m?.Length!=12)throw new ArgumentException("Missing socket matrix");
                    foreach(float v in socket.m)if(float.IsNaN(v)||float.IsInfinity(v))throw new ArgumentException("Invalid socket transform");
                }
            }
            var seen = new HashSet<string>();
            foreach (var b in boards)
            {
                if (!seen.Add(b.id) || b.cycle < 0 || b.cycle >= cycles.Length ||
                    b.left.Length * b.right.Length != b.roles.Length)
                    throw new ArgumentException("Invalid board " + b.id);
                foreach (var a in b.left) foreach (var z in b.right) b.Keys(a, z);
            }
            foreach (var route in cycles) { GetMutation(route.first); GetMutation(route.second); }
        }
    }

    public sealed class Seeded
    {
        uint word;
        static uint Mix(uint seed)
        {
            unchecked
            {
                seed = (seed ^ (seed >> 16)) * 0x85ebca6bu;
                seed = (seed ^ (seed >> 13)) * 0xc2b2ae35u;
                return seed ^ (seed >> 16);
            }
        }
        public Seeded(uint seed)
        {
            word = Mix(seed ^ 0x9e3779b9u);
            if (word == 0) word = 0x5eed1u;
        }
        public static int RouteIndex(uint seed, int count) { return (int)(((ulong)seed * (uint)count) >> 32); }
        public static uint ForStage(uint seed, int stage)
        {
            unchecked { return Mix(seed + (uint)(stage + 1) * 0x9e3779b9u); }
        }
        public double Next()
        {
            unchecked { word ^= word << 13; word ^= word >> 17; word ^= word << 5; }
            return word / 4294967296.0;
        }
    }

    public sealed class Body
    {
        readonly Rules rules;
        public readonly List<string>[] Parts = { new List<string>(), new List<string>() };
        public readonly string[] Mutations = new string[2];
        public int Failures { get; private set; }
        public int Cycle { get; private set; }
        public bool Restored { get { return Full(0) && Full(1); } }
        public bool Full(int i) { return Parts[i].Count == rules.parts.Length; }
        public bool Has(int i, string id) { return Parts[i].Contains(id); }
        public string Form(int i) { return Mutations[i] ?? (i == 0 ? "sword" : "wand"); }
        public Body(Rules config, int cycle = 0) { rules = config; Cycle = cycle; }
        public Body Copy()
        {
            var copy = new Body(rules, Cycle);
            for (int i = 0; i < 2; i++) { copy.Mutations[i] = Mutations[i]; copy.Parts[i].AddRange(Parts[i]); }
            copy.Failures = Failures;
            return copy;
        }
        public bool Grant(int i, string id)
        {
            if (id == null || Has(i,id) || !Array.Exists(rules.parts, p => p.id == id)) return false;
            Parts[i].Add(id);
            Parts[i].Sort((a,b) => Array.FindIndex(rules.parts,p => p.id == a).CompareTo(Array.FindIndex(rules.parts,p => p.id == b)));
            return true;
        }
        public double Action(int i) { return 1 + ((Has(i,"leftArm")?1:0)+(Has(i,"rightArm")?1:0)) * rules.actionBonus; }
        public double Speed(int i, string form)
        {
            double speed = 1 + ((Has(i,"leftLeg")?1:0)+(Has(i,"rightLeg")?1:0)) * rules.walkBonus;
            return form == "shield" && Mutations[i] == form ? .85 * speed : speed;
        }
        public Mutation Fail(int stage)
        {
            var r = rules.cycles[Cycle];
            bool second = Cycle >= 2 ? Failures > 0 :
                stage == 1 || (stage != 0 && Array.IndexOf(Mutations, r.first) >= 0);
            var form = rules.GetMutation(second ? r.second : r.first);
            Mutations[form.seat] = form.id;
            Failures++;
            return form;
        }
        public string Branch(int stage)
        {
            if (stage < 1 || stage > 2 || Mutations[0] == null && Mutations[1] == null) return null;
            foreach (var b in rules.boards) if (b.cycle == Cycle && b.stage == stage) return b.id;
            return null;
        }
    }

    public sealed class Story
    {
        public readonly uint Seed;
        public Body Body { get; private set; }
        public int Stage { get; private set; }
        public readonly string[] Played = new string[3];
        public int Sealed { get; private set; }
        public bool Complete { get { return Sealed == Played.Length; } }
        public bool TrueEnding { get { return Complete && Body.Restored; } }
        Body checkpoint;
        public Story(Rules rules, uint seed)
        {
            Seed = seed;
            Body = new Body(rules, Seeded.RouteIndex(seed,rules.cycles.Length));
        }
        public uint StageSeed { get { return Seeded.ForStage(Seed, Stage); } }
        public Mutation FinishGate(bool success,string leftPart=null,string rightPart=null)
        {
            if (Stage >= 3) throw new InvalidOperationException("Boss already reached");
            Played[Stage] = Body.Branch(Stage);
            Mutation change = null;
            if (success) { Body.Grant(0,leftPart); Body.Grant(1,rightPart); }
            else change = Body.Fail(Stage);
            if (++Stage == 3) checkpoint = Body.Copy();
            return change;
        }
        public void RetryBoss()
        {
            if (checkpoint == null) throw new InvalidOperationException("Boss has not started");
            Body = checkpoint.Copy(); Sealed = 0;
        }
        public int SealReward(string leftPart, string rightPart)
        {
            if (Stage != 3 || Complete) throw new InvalidOperationException("No remaining boss sector");
            int seconds = (Body.Full(0) ? 5 : 0) + (Body.Full(1) ? 5 : 0);
            Body.Grant(0,leftPart); Body.Grant(1,rightPart);
            Sealed++;
            return seconds;
        }
    }

    // The host decides where to store the two records. Restoring a story must not mutate this session.
    public sealed class Endless
    {
        public sealed class Round
        {
            public int stage, duration, needed;
            public string branch;
            public string[] forms, bossBranches;
        }
        sealed class Bag
        {
            readonly int count;
            readonly List<int> left = new List<int>();
            int last = -1;
            public Bag(int n) { count = n; }
            public int Draw(Func<double> random)
            {
                if (left.Count == 0) for (int i=0;i<count;i++) left.Add(i);
                var choices = left.Count > 1 ? left.FindAll(x => x != last) : left;
                last = choices[(int)(random()*choices.Count)];
                left.Remove(last);
                return last;
            }
        }
        readonly Rules rules;
        readonly Func<double> random;
        readonly Bag bag;
        readonly Bag[] pairs;
        readonly List<string> recent = new List<string>();
        public int Number { get; private set; }
        public int Lives { get; private set; } = 3;
        public int Wins { get; private set; }
        public int Score { get; private set; }
        public int BestWins { get; private set; }
        public int BestScore { get; private set; }
        public bool Assisted { get; private set; }
        public bool Record { get; private set; }
        public bool Over { get { return Lives == 0; } }
        public Round Current { get; private set; }

        public Endless(Rules rules, Func<double> random, int bestWins=0, int bestScore=0)
        {
            this.rules = rules;
            this.random = random;
            BestWins=bestWins; BestScore=bestScore;
            bag = new Bag(3 + rules.boards.Length);
            pairs = Array.ConvertAll(rules.boards,b => new Bag(b.roles.Length));
        }
        public Round Next()
        {
            if (Over || Current != null) return null;
            bool boss = ++Number % 5 == 0;
            var r = new Round { forms = new []{"sword","wand"}, duration=boss?110:Math.Max(45,75-2*(Number-1)),
                needed = boss || Number <= 5 ? 2 : 3 };
            if (boss)
            {
                r.stage = 3; r.bossBranches = new string[1+recent.Count];
                recent.CopyTo(r.bossBranches,1);
            }
            else
            {
                int draw = bag.Draw(random);
                if (draw < 3) r.stage=draw;
                else
                {
                    var b = rules.boards[draw-3];
                    var pair = b.roles[pairs[draw-3].Draw(random)];
                    r.stage=b.stage; r.branch=b.id; r.forms=new []{pair.left,pair.right};
                    recent.Remove(b.id);recent.Add(b.id);
                    if(recent.Count>2)recent.RemoveAt(0);
                }
            }
            Current=r;
            return r;
        }
        public string[] Finish(bool win, Body body, bool assisted=false)
        {
            if(Current==null)return null;
            Assisted |= assisted;
            var losses=new string[2];
            if(win)
            {
                Wins++;
                Score+=1+(body.Full(0)?1:0)+(body.Full(1)?1:0);
                if(Current.bossBranches!=null)Lives=Math.Min(3,Lives+1);
            }
            else
            {
                int a=body.Parts[0].Count,b=body.Parts[1].Count;
                int seat=a==b?(random()<.5?0:1):(a>b?0:1);
                var take=body.Parts[seat];
                if(take.Count>0)
                {
                    int k=(int)(random()*take.Count);
                    losses[seat]=take[k];take.RemoveAt(k);
                }
                if(--Lives==0&&!Assisted)
                {
                    Record=Wins>BestWins;BestWins=Math.Max(BestWins,Wins);BestScore=Math.Max(BestScore,Score);
                }
            }
            Current=null;
            return losses;
        }
    }
}
