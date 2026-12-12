using System;

namespace CoopHell
{
    public enum ReelKind { Intro, Encore, Normal, Restored }

    // All values are milliseconds. This clock owns no Unity objects or coroutines.
    // The camera can continue across a shared set even as the speaker and text change.
    public sealed class StoryReel
    {
        readonly Storyboard book;
        readonly Shot[] shots;
        double remaining, carried, fadeStart;
        int cue, beat;
        public readonly ReelKind Kind;
        public readonly bool ReducedMotion;
        public bool Auto = true, Paused;
        public int Index { get; private set; }
        public double Elapsed { get; private set; }
        public bool Ended { get; private set; }
        public string Spoken { get; private set; }
        public Shot Current { get { return shots[Index]; } }
        public int Count { get { return shots.Length; } }
        public double SetTime { get { return carried + Elapsed; } }
        public double Progress { get { return Current.dwell>0 ? 1-remaining/Current.dwell : 1; } }
        public bool IsCard { get { return !string.IsNullOrEmpty(Current.title); } }
        public bool Fading { get { return fadeStart>=0; } }
        public bool Transformed { get { return Current.id=="cast" && Elapsed>=book.spellTiming.spawn; } }
        public string Artwork { get { return Current.id=="cast" && Elapsed>=book.spellTiming.impact ? book.clearedThrone : Current.art; } }
        public double Fade
        {
            get
            {
                int ms=Current.fadeOut>0 ? Current.fadeOut : book.titleFade;
                return Fading ? Math.Min(1,(Elapsed-fadeStart)/Math.Max(1,ms)) : 0;
            }
        }
        public WordBeat Mouth
        {
            get
            {
                if(beat<=0 || Current.beats==null)return null;
                var word=Current.beats[beat-1];
                return Elapsed<word.at+word.hold ? word : null;
            }
        }
        public event Action<string> Signal;

        public StoryReel(Storyboard storyboard,ReelKind kind,bool reducedMotion=false)
        {
            book=storyboard ?? throw new ArgumentNullException(nameof(storyboard));
            Kind=kind;ReducedMotion=reducedMotion;
            shots=kind==ReelKind.Normal ? book.outroShots : kind==ReelKind.Restored ? book.restoredShots :
                kind==ReelKind.Encore ? new[]{book.encore} : book.introShots;
            if(shots==null||shots.Length==0)throw new ArgumentException("Empty reel");
            Load(0);
        }
        void Load(int index)
        {
            var next=shots[index];
            carried=index>0&&!string.IsNullOrEmpty(next.set)&&next.set==Current.set ? SetTime : 0;
            Index=index;Elapsed=0;remaining=next.dwell;cue=beat=0;fadeStart=-1;
            Spoken=ReducedMotion?Current.line??"":string.Empty;
        }
        void ReadCues()
        {
            var signals=Current.signals;
            while(signals!=null&&cue<signals.Length&&signals[cue].at<=Elapsed)
            {
                var signal=signals[cue++];
                Signal?.Invoke(signal.sound);
            }
            var words=Current.beats;
            while(words!=null&&beat<words.Length&&words[beat].at<=Elapsed)
            {
                var word=words[beat++];
                if(!ReducedMotion)Spoken+=(beat==1?"":" ")+word.word;
            }
        }
        void Advance()
        {
            if(Index==shots.Length-1){Ended=true;return;}
            if(!ReducedMotion&&!string.IsNullOrEmpty(shots[Index+1].title))fadeStart=Elapsed;
            else Load(Index+1);
        }
        public void Press()
        {
            if(Ended||Paused||Fading)return;
            if(Current.id=="cast"&&!Transformed)
            {
                Elapsed=book.spellTiming.settled;
                remaining=Math.Min(remaining,Math.Max(0,Current.dwell-Elapsed));
                ReadCues();
            }
            else Advance();
        }
        public void Skip(){Ended=true;}
        public void Tick(double milliseconds)
        {
            if(Paused||Ended||IsCard||milliseconds<=0)return;
            if(double.IsNaN(milliseconds)||double.IsInfinity(milliseconds))throw new ArgumentOutOfRangeException(nameof(milliseconds));
            Elapsed+=milliseconds;
            if(Auto)remaining=Math.Max(0,remaining-milliseconds);
            ReadCues();
            if(Fading){if(Fade>=1)Load(Index+1);}
            else if(Auto&&remaining==0)Advance();
        }
    }
}
