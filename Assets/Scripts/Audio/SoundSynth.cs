using System;
using System.Collections.Generic;

// 효과음 이름. 프로토타입 HTML의 sound(name) 이름을 그대로 쓴다.
public static class SoundId
{
    public const string Count = "count";
    public const string Go = "go";
    public const string Door = "door";
    public const string Coin = "coin";
    public const string Win = "win";
    public const string Lose = "lose";
    public const string Spell = "spell";
    public const string Hit = "hit";
    public const string Boss = "boss";
    public const string Flip = "flip";
    public const string Confirm = "confirm";
    public const string TurnLeft = "turnLeft";
    public const string TurnRight = "turnRight";
    public const string WitchCurse = "witchCurse";
    public const string WardBreak = "wardBreak";
    public const string RelaySword = "relaySword";
    public const string RelayWand = "relayWand";
    public const string CartDepart = "cartDepart";
    public const string CartSwitch = "cartSwitch";
    public const string CartLand = "cartLand";
    public const string CartSwing = "cartSwing";
    public const string CartBolt = "cartBolt";
    public const string CartParry = "cartParry";
    public const string CartHostileShot = "cartHostileShot";
    public const string CartJump = "cartJump";
    public const string CartShield = "cartShield";
    public const string CartBreak = "cartBreak";
    public const string CartHit = "cartHit";
    public const string CartAmbush = "cartAmbush";
    public const string CartClimax = "cartClimax";
    public const string CartBrake = "cartBrake";
    public const string CartShut = "cartShut";
    public const string CartUpgrade = "cartUpgrade";
    // 마녀 대사. 프로토타입은 음성 합성(TTS)이 없을 때 이 짧은 소리로 대신한다. 명령 대사(주문, 결계 돌리기)는 Cast
    public const string WitchTaunt = "witchTaunt";
    public const string WitchCast = "witchCast";

    // 대장간(프로토타입에 없는 소리, tone·scrape 표로 만든 것): 망치, 금빛 도달, 과열, 식음, 담금질
    public const string ForgeHammer = "forgeHammer";
    public const string ForgeReady = "forgeReady";
    public const string ForgeOverheat = "forgeOverheat";
    public const string ForgeCool = "forgeCool";
    public const string ForgeQuench = "forgeQuench";

    // 지하 감옥(프로토타입에 없는 소리): 유령 치기, 꽝, 열쇠 얻기, 다이얼 딸깍, 핀 꽂힘, 금고 걸림
    public const string PrisonHit = "prisonHit";
    public const string PrisonMiss = "prisonMiss";
    public const string PrisonKey = "prisonKey";
    public const string PrisonClick = "prisonClick";
    public const string PrisonPin = "prisonPin";
    public const string PrisonJam = "prisonJam";
    // 금고 바늘이 홈에 맞음, 유령이 자리를 바꿈
    public const string PrisonReady = "prisonReady";
    public const string PrisonShuffle = "prisonShuffle";

    // 도(0), 미(1), 솔(2)
    public static string Note(int tone)
    {
        return "note" + Math.Max(0, Math.Min(2, tone));
    }
}

// 효과음 합성기. 프로토타입 HTML은 효과음을 파일 없이 WebAudio로 만든다(tone, scrape, 광차 바퀴 소리).
// 같은 계산으로 PCM을 만들어 GameAudioHelper가 AudioClip으로 쓴다. 순수 C#이다.
public static class SoundSynth
{
    public const int SampleRate = 44100;
    // 프로토타입 master 게인
    public const float Master = 0.55f;

    private enum Wave
    {
        Sine,
        Triangle,
        Square,
        Sawtooth
    }

    private struct Voice
    {
        public bool Noise;
        public double Freq;
        public double Delay;
        public double Duration;
        public Wave Wave;
        public double Level;
        public double End;
        public double Pan;
    }

    public static readonly string[] All =
    {
        SoundId.Count, SoundId.Go, SoundId.Door, SoundId.Coin, SoundId.Win, SoundId.Lose, SoundId.Spell, SoundId.Hit,
        SoundId.Boss, SoundId.Flip, SoundId.Confirm, SoundId.TurnLeft, SoundId.TurnRight, SoundId.WitchCurse, SoundId.WardBreak,
        SoundId.RelaySword, SoundId.RelayWand, SoundId.CartDepart, SoundId.CartSwitch, SoundId.CartLand, SoundId.CartSwing,
        SoundId.CartBolt, SoundId.CartParry, SoundId.CartHostileShot, SoundId.CartJump, SoundId.CartShield, SoundId.CartBreak,
        SoundId.CartHit, SoundId.CartAmbush, SoundId.CartClimax, SoundId.CartBrake, SoundId.CartShut, SoundId.CartUpgrade,
        SoundId.WitchTaunt, SoundId.WitchCast, SoundId.ForgeHammer, SoundId.ForgeReady, SoundId.ForgeOverheat, SoundId.ForgeCool,
        SoundId.ForgeQuench, SoundId.PrisonHit, SoundId.PrisonMiss, SoundId.PrisonKey, SoundId.PrisonClick, SoundId.PrisonPin,
        SoundId.PrisonJam, SoundId.PrisonReady, SoundId.PrisonShuffle, "note0", "note1", "note2"
    };

    private static Voice Tone(double freq, double delay, double duration, Wave wave = Wave.Triangle, double level = 0.12, double end = -1, double pan = 0)
    {
        return new Voice { Freq = freq, Delay = delay, Duration = duration, Wave = wave, Level = level, End = end < 0 ? freq : end, Pan = pan };
    }

    private static Voice Scrape(double startHz, double endHz, double duration, double volume)
    {
        return new Voice { Noise = true, Freq = startHz, End = endHz, Duration = duration, Level = volume };
    }

    // 프로토타입 sound(name)의 표
    private static List<Voice> Recipe(string name)
    {
        List<Voice> v = new List<Voice>();
        const Wave T = Wave.Triangle;
        const Wave S = Wave.Sine;
        const Wave Q = Wave.Square;
        const Wave W = Wave.Sawtooth;

        if (name.StartsWith("note", StringComparison.Ordinal))
        {
            double[] notes = { 261.63, 329.63, 392 };
            int index = name.Length > 4 ? name[4] - '0' : 2;
            v.Add(Tone(index >= 0 && index < 3 ? notes[index] : 392, 0, 0.38, T, 0.34));
            return v;
        }

        switch (name)
        {
            case SoundId.RelaySword: v.Add(Tone(392, 0, .09, T, .075, 430, -.55)); v.Add(Tone(587, .065, .17, S, .08, 587, -.4)); break;
            case SoundId.RelayWand: v.Add(Tone(494, 0, .09, S, .08, 530, .55)); v.Add(Tone(740, .065, .17, T, .07, 740, .4)); break;
            case SoundId.CartDepart: v.Add(Tone(146, 0, .35, T, .14, 294)); v.Add(Tone(440, .14, .32, S, .13, 660)); break;
            case SoundId.CartSwitch: v.Add(Scrape(2800, 720, .14, .22)); v.Add(Tone(185, 0, .052, T, .12, 115)); break;
            case SoundId.CartLand: v.Add(Tone(115, 0, .105, T, .13, 47)); v.Add(Scrape(920, 310, .10, .15)); break;
            case SoundId.CartSwing: v.Add(Scrape(4400, 610, .19, .30)); v.Add(Tone(145, .08, .07, T, .04, 66, -.45)); break;
            case SoundId.CartBolt: v.Add(Tone(460, 0, .13, S, .13, 990, .40)); v.Add(Tone(920, .065, .18, T, .07, 760, .50)); break;
            case SoundId.CartParry: v.Add(Tone(740, 0, .11, S, .105, 1047, .30)); v.Add(Tone(1320, .055, .18, T, .075, 1650, .42)); break;
            case SoundId.CartHostileShot: v.Add(Tone(330, 0, .21, T, .072, 146, -.16)); break;
            case SoundId.CartJump: v.Add(Tone(230, 0, .24, T, .13, 680)); break;
            case SoundId.CartShield: v.Add(Tone(735, 0, .21, S, .14, 390, .44)); v.Add(Tone(980, .06, .29, T, .07, 550)); break;
            case SoundId.CartBreak: v.Add(Tone(160, 0, .095, W, .09, 72, -.4)); v.Add(Tone(530, .05, .16, T, .11, 680)); break;
            case SoundId.CartHit: v.Add(Tone(104, 0, .20, W, .14, 41)); v.Add(Tone(144, .08, .10, T, .1, 58)); break;
            case SoundId.CartAmbush: v.Add(Tone(196, 0, .23, T, .11)); v.Add(Tone(261, .17, .24, T, .11)); break;
            case SoundId.CartClimax: v.Add(Tone(147, 0, .44, T, .14, 220)); v.Add(Tone(392, .22, .38, S, .16, 523)); break;
            case SoundId.CartBrake: v.Add(Tone(620, 0, .32, S, .10, 330)); v.Add(Tone(440, .26, .26, T, .10, 220)); break;
            case SoundId.CartShut: v.Add(Tone(82, 0, .38, T, .16, 42)); v.Add(Tone(370, .20, .24, S, .10, 554)); break;
            case SoundId.CartUpgrade:
                double[] up = { 392, 494, 587, 784, 988 };
                for (int i = 0; i < up.Length; i++) v.Add(Tone(up[i], i * .07, .46, S, .13));
                break;
            case SoundId.Count: v.Add(Tone(330, 0, .12, T, .19)); break;
            case SoundId.Go: v.Add(Tone(523, 0, .13, T, .21)); v.Add(Tone(784, .075, .20, T, .18)); break;
            case SoundId.Door: v.Add(Tone(95, 0, .42, W, .12, 36)); v.Add(Tone(158, .28, .13, T, .13, 66)); break;
            case SoundId.Coin: v.Add(Tone(790, 0, .10, Q, .055)); v.Add(Tone(1184, .09, .26, Q, .045)); break;
            case SoundId.Win:
                double[] win = { 392, 494, 587, 784 };
                for (int i = 0; i < win.Length; i++) v.Add(Tone(win[i], i * .065, .22, T, .21));
                break;
            case SoundId.Lose:
                double[] lose = { 294, 233, 175 };
                for (int i = 0; i < lose.Length; i++) v.Add(Tone(lose[i], i * .12, .28, T, .16));
                break;
            case SoundId.Spell: v.Add(Tone(390, 0, .18, T, .12, 960)); break;
            case SoundId.Hit: v.Add(Tone(190, 0, .10, W, .10, 48)); break;
            case SoundId.Boss: v.Add(Tone(155, 0, .55, W, .11, 58)); break;
            case SoundId.TurnLeft:
            case SoundId.TurnRight:
            {
                int side = name == SoundId.TurnLeft ? -1 : 1;
                v.Add(Tone(84, 0, .50, T, .17, 47, side * -.45));
                double[] delays = { 0, .13, .28 };
                for (int i = 0; i < 3; i++) v.Add(Tone(190 + i * 58, delays[i], .12, T, .082, 94 + i * 20, (i - 1) * side * .65));
                break;
            }
            case SoundId.WitchCurse: v.Add(Tone(262, 0, .49, S, .18, 466)); v.Add(Tone(311, .15, .46, T, .12, 698)); break;
            case SoundId.WardBreak:
                double[] ward = { 196, 294, 392, 494, 587 };
                for (int i = 0; i < ward.Length; i++) v.Add(Tone(ward[i], i * .1, .74, T, .18, ward[i] * 1.12));
                break;
            case SoundId.Flip: v.Add(Tone(310, 0, .065, Q, .038, 425)); break;
            // 프로토타입 witchChime
            case SoundId.WitchCast: v.Add(Tone(273, 0, .11, S, .13, 420)); v.Add(Tone(410, .078, .155, T, .105, 296)); v.Add(Tone(618, .102, .106, S, .035, 456)); break;
            case SoundId.WitchTaunt: v.Add(Tone(374, 0, .096, T, .10, 333)); v.Add(Tone(337, .072, .166, S, .114, 208)); v.Add(Tone(531, .098, .115, S, .035, 350)); break;
            case SoundId.ForgeHammer: v.Add(Tone(1568, 0, .16, Q, .05, 1480)); v.Add(Tone(2093, .005, .12, S, .06, 1975)); v.Add(Tone(120, 0, .09, W, .1, 55)); v.Add(Scrape(5200, 1800, .07, .12)); break;
            case SoundId.ForgeReady: v.Add(Tone(659, 0, .12, S, .11)); v.Add(Tone(988, .07, .22, T, .1)); break;
            case SoundId.ForgeOverheat: v.Add(Tone(140, 0, .3, W, .08, 110)); v.Add(Scrape(1600, 400, .32, .12)); break;
            case SoundId.ForgeCool: v.Add(Tone(392, 0, .14, T, .1, 330)); v.Add(Tone(294, .12, .22, T, .09, 220)); break;
            case SoundId.ForgeQuench: v.Add(Scrape(7000, 900, .62, .3)); v.Add(Tone(523, .05, .16, S, .07, 784)); break;
            case SoundId.PrisonHit: v.Add(Tone(520, 0, .1, S, .1, 760)); v.Add(Scrape(2600, 900, .09, .1)); break;
            case SoundId.PrisonMiss: v.Add(Tone(220, 0, .16, Q, .05, 180)); v.Add(Tone(196, .1, .2, T, .08, 150)); break;
            case SoundId.PrisonKey:
                double[] key = { 784, 988, 1175, 1568 };
                for (int i = 0; i < key.Length; i++) v.Add(Tone(key[i], i * .06, .28, S, .1));
                break;
            case SoundId.PrisonClick: v.Add(Tone(1900, 0, .025, Q, .03, 1600)); break;
            case SoundId.PrisonPin: v.Add(Tone(180, 0, .08, W, .1, 90)); v.Add(Tone(880, .04, .14, T, .08, 990)); break;
            case SoundId.PrisonReady: v.Add(Tone(880, 0, .07, Q, .05)); v.Add(Tone(1320, .05, .16, S, .09)); break;
            case SoundId.PrisonShuffle: v.Add(Scrape(1800, 5200, .22, .14)); v.Add(Tone(330, 0, .2, S, .05, 520)); break;
            case SoundId.PrisonJam: v.Add(Tone(110, 0, .25, W, .1, 80)); v.Add(Scrape(900, 300, .2, .14)); break;
            // confirm 등 표에 없는 이름은 프로토타입 default
            default: v.Add(Tone(480, 0, .08, T, .15, 700)); break;
        }

        return v;
    }

    // 스테레오 인터리브(L, R) PCM. master 게인 포함
    public static float[] Render(string name)
    {
        List<Voice> voices = Recipe(name);
        double length = 0;
        for (int i = 0; i < voices.Count; i++) length = Math.Max(length, voices[i].Delay + voices[i].Duration + 0.03);

        int frames = (int)Math.Ceiling(length * SampleRate);
        float[] data = new float[frames * 2];
        for (int i = 0; i < voices.Count; i++)
        {
            if (voices[i].Noise) RenderScrape(voices[i], data);
            else RenderTone(voices[i], data);
        }

        return data;
    }

    // 프로토타입 tone(): 주파수와 게인을 지수 곡선으로 바꾼다. 게인은 0.008초에 level까지 올랐다가 duration에 사라진다.
    private static void RenderTone(Voice v, float[] data)
    {
        double end = Math.Max(28, v.End);
        int start = (int)(v.Delay * SampleRate);
        int count = (int)((v.Duration + 0.02) * SampleRate);
        double panL = 1;
        double panR = 1;
        if (v.Pan != 0)
        {
            double x = (v.Pan + 1) * 0.5;
            panL = Math.Cos(x * Math.PI * 0.5);
            panR = Math.Sin(x * Math.PI * 0.5);
        }

        double phase = 0;
        for (int i = 0; i < count; i++)
        {
            int frame = start + i;
            if (frame * 2 + 1 >= data.Length) break;

            double t = (double)i / SampleRate;
            double freq = t < v.Duration ? v.Freq * Math.Pow(end / v.Freq, t / v.Duration) : end;
            phase += freq / SampleRate;
            phase -= Math.Floor(phase);
            double sample = Oscillator(v.Wave, phase) * Envelope(t, 0.008, v.Duration, v.Level) * Master;
            data[frame * 2] += (float)(sample * panL);
            data[frame * 2 + 1] += (float)(sample * panR);
        }
    }

    private static double Oscillator(Wave wave, double phase)
    {
        switch (wave)
        {
            case Wave.Sine: return Math.Sin(phase * Math.PI * 2);
            case Wave.Square: return phase < 0.5 ? 1 : -1;
            case Wave.Sawtooth: return 2 * phase - 1;
            default: return 1 - 4 * Math.Abs(phase - 0.5);
        }
    }

    // 0.0001에서 attack까지 지수로 올라 peak, duration에 다시 0.0001
    private static double Envelope(double t, double attack, double duration, double peak)
    {
        if (t >= duration) return 0;
        if (t < attack) return 0.0001 * Math.Pow(peak / 0.0001, t / attack);
        return peak * Math.Pow(0.0001 / peak, (t - attack) / (duration - attack));
    }

    // 프로토타입 scrape(): 흰 소음을 대역 통과 필터(Q 0.85)로 거르고, 중심 주파수를 지수 곡선으로 옮긴다. 게인은 0.018초에 오른다.
    private static void RenderScrape(Voice v, float[] data)
    {
        int start = (int)(v.Delay * SampleRate);
        int count = (int)((v.Duration + 0.01) * SampleRate);
        uint word = 0x2fa7;
        double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
        for (int i = 0; i < count; i++)
        {
            int frame = start + i;
            if (frame * 2 + 1 >= data.Length) break;

            word = unchecked(word * 1664525u + 1013904223u);
            double input = word / 2147483648.0 - 1;
            double t = (double)i / SampleRate;
            double freq = t < v.Duration ? v.Freq * Math.Pow(v.End / v.Freq, t / v.Duration) : v.End;
            double w0 = 2 * Math.PI * freq / SampleRate;
            double alpha = Math.Sin(w0) / (2 * 0.85);
            double a0 = 1 + alpha;
            double output = (alpha * input - alpha * x2 + 2 * Math.Cos(w0) * y1 - (1 - alpha) * y2) / a0;
            x2 = x1;
            x1 = input;
            y2 = y1;
            y1 = output;

            double sample = output * Envelope(t, 0.018, v.Duration, v.Level) * Master;
            data[frame * 2] += (float)sample;
            data[frame * 2 + 1] += (float)sample;
        }
    }

    // 프로토타입 cartWheels의 2초짜리 반복 소리(모노, 22050Hz). 재생 속도와 크기는 광차 속도에 맞춰 바꾼다.
    public const int WheelRate = 22050;

    public static float[] RenderWheels()
    {
        const double duration = 2;
        int length = (int)(WheelRate * duration);
        float[] samples = new float[length];
        uint rand = 131;
        double roll = 0;
        for (int i = 0; i < length; i++)
        {
            rand = unchecked(rand * 1664525u + 1013904223u);
            roll = 0.91 * roll + 0.09 * (2.0 * rand / 4294967296.0 - 1);
            double t = (double)i / WheelRate;
            double beat = t % 0.5;
            double second = Math.Max(0, beat - 0.122);
            double knock = Math.Exp(-beat * 61) + (beat > 0.122 ? 0.62 * Math.Exp(-second * 74) : 0);
            double metal = Math.Sin(2 * Math.PI * t * 162) + 0.38 * Math.Sin(2 * Math.PI * t * 369);
            double fade = Math.Min(1, Math.Min(t * 100, (duration - t) * 100));
            samples[i] = (float)(fade * (roll * 0.47 + (metal * 0.18 + roll * 0.6) * knock));
        }

        return samples;
    }
}
