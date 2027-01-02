using UnityEngine;

// Keep legacy UI and projectile cues separate from synthesized combat effects.
public static class PrototypeAudio
{
    public enum Cue { Block, Shield, Hit, Bounce, Warning, Beam, Unlock, Dodge, Over, Bolt, Charge, Ray, HeavyRay, Rush,
        Tension, PluckL, PluckR, Ember, Spawn, Flare, Crack, Burst, Deflect, Spear, Slip }

    private static readonly string[] Names =
        { "block", "shield", "hit", "bounce", "warning", "beam", "unlock", "dodge", "over" };
    private static AudioClip[] clips;
    private static AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        nextCharge = nextRay = 0;
        clips = null;
        source = null;
    }


    // Build once, independent of gameplay RNG. Phase is integrated in cycles.
    private static float[] Synthesize(Cue cue, int rate)
    {
        bool shot = cue == Cue.Bolt, charge = cue == Cue.Charge;
        bool gate = cue == Cue.Rush, heavy = cue == Cue.HeavyRay;
        double length = shot ? .155 : charge ? .36 : gate ? .84 : heavy ? .63 : .43;
        float[] data = new float[(int)(rate * length)];
        var rng = new System.Random(410 + (int)cue);
        double phase = 0, bass = 0, smooth = 0, previous = 0;
        const double tau = 2 * System.Math.PI;
        for (int i = 0; i < data.Length; i++)
        {
            double t = (double)i / rate, u = t / length;
            double noise = 2 * rng.NextDouble() - 1;
            smooth += .22 * (noise - smooth);
            double air = smooth - previous;
            previous += .045 * air;
            double hz = shot ? 320 + 1450 * System.Math.Exp(-52*t) :
                charge ? 340 + 780*u*u :
                (heavy ? 96 : gate ? 132 : 205) + 1160 * System.Math.Exp(-32*t) + 42*(1-u);
            phase += tau * hz / rate;
            bass += tau * ((shot ? 112 : heavy ? 49 : 72) + 135*System.Math.Exp(-36*t)) / rate;
            double attack = System.Math.Min(1, t / (charge ? .035 : .002));
            double release = System.Math.Min(1, (length-t) / .024);
            double signal;
            if (charge)
                signal = (.035 + .065*u) * (System.Math.Sin(phase) + .24*System.Math.Sin(phase*2)) *
                    (.74 + .26*System.Math.Cos(tau*16*t));
            else if (shot)
                signal = (.32*System.Math.Sin(phase) + .1*System.Math.Sin(2*phase) + .29*air) *
                    System.Math.Exp(-27*t) + .26*System.Math.Sin(bass)*System.Math.Exp(-31*t);
            else
            {
                double sweep = System.Math.Sin(phase + .9*System.Math.Sin(phase*1.99));
                double body = (heavy ? .39 : .26)*System.Math.Sin(bass)*System.Math.Exp(-10*t);
                double flutter = .8 + .2*System.Math.Cos(tau*(gate ? 9 : 24)*t);
                signal = body + .23*sweep*System.Math.Exp(-7*t) +
                    (.54*air + .065*System.Math.Sin(phase*2))*flutter*System.Math.Exp(-3.8*u);
            }
            data[i] = (float)(signal * attack * release);
        }
        return data;
    }


    // A short resonant transient and filtered air, rendered once per cue.
    private static float[] PhaseSamples(Cue cue, int rate)
    {
        double duration, start, end, body, air, level;
        switch (cue)
        {
            //                  seconds  sweep Hz            bass   hiss   gain
            case Cue.Tension:  duration=.22; start=390; end=810; body=0; air=.09; level=.16; break;
            case Cue.PluckL:
            case Cue.PluckR:   duration=.25; start=990; end=340; body=165; air=.24; level=.26; break;
            case Cue.Ember:    duration=.13; start=1320; end=380; body=155; air=.26; level=.23; break;
            case Cue.Spawn:    duration=.18; start=120; end=360; body=74; air=.13; level=.18; break;
            case Cue.Flare:    duration=.21; start=590; end=140; body=87; air=.45; level=.24; break;
            case Cue.Crack:    duration=.09; start=920; end=260; body=130; air=1.1; level=.24; break;
            case Cue.Burst:    duration=.33; start=475; end=58; body=71; air=1.5; level=.39; break;
            case Cue.Deflect:  duration=.16; start=640; end=1700; body=180; air=.32; level=.22; break;
            case Cue.Spear:    duration=.35; start=1280; end=155; body=95; air=1.6; level=.32; break;
            default:           duration=.15; start=680; end=1080; body=0; air=.16; level=.14; break;
        }
        bool pan = cue == Cue.PluckL || cue == Cue.PluckR;
        int count = (int)(rate*duration);
        float[] data = new float[count * (pan ? 2 : 1)];
        var random = new System.Random(1900+(int)cue);
        double phase=0, low=0, filter=0, slow=0;
        const double tau = 2*System.Math.PI;
        for (int i=0; i<count; i++)
        {
            double t=(double)i/rate, u=(double)i/count;
            double hz = start < end ? start+(end-start)*u : end+(start-end)*System.Math.Exp(-6*u);
            phase += tau*hz/rate;
            low += tau*body*(1+.95*System.Math.Exp(-15*u))/rate;
            filter += .38*(2*random.NextDouble()-1-filter);
            slow += .08*(filter-slow);
            double attack = System.Math.Min(1,t/(cue==Cue.Spear ? .043 : .002));
            double env = attack*(1-u)*(1-u);
            double tone = .63*System.Math.Sin(phase)+.22*System.Math.Sin(phase*2.013)*System.Math.Exp(-4*u);
            double sound = level*env*(tone+.57*System.Math.Sin(low)+air*(filter-slow));
            if (pan)
            {
                double position = (.5-u)*(cue==Cue.PluckL ? 1 : -1);
                data[2*i]=(float)(sound*(.8+position));
                data[2*i+1]=(float)(sound*(.8-position));
            }
            else data[i]=(float)sound;
        }
        return data;
    }

    private static AudioClip Build(Cue cue)
    {
        const int rate = 44100;
        int channels = cue == Cue.PluckL || cue == Cue.PluckR ? 2 : 1;
        float[] samples = (int)cue >= (int)Cue.Tension ? PhaseSamples(cue, rate) : Synthesize(cue, rate);
        var clip = AudioClip.Create(cue.ToString(), samples.Length / channels, channels, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static double[] nextPhaseSound;
    private static double nextCharge, nextRay;
    public static void Play(Cue cue)
    {
        if (source == null)
        {
            GameObject audioObject = new GameObject("Prototype Sound Effects");
            Object.DontDestroyOnLoad(audioObject);
            source = audioObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            clips = new AudioClip[(int)Cue.Slip + 1];
            nextPhaseSound = new double[clips.Length];
            for (int i = 0; i < clips.Length; i++)
                clips[i] = i < Names.Length ? Resources.Load<AudioClip>("PrototypeAudio/" + Names[i]) : Build((Cue)i);
        }

        // A paired set of rails should sound like one discharge.
        double now = AudioSettings.dspTime;
        if (cue == Cue.Charge)
        {
            if (now < nextCharge) return;
            nextCharge = now + .085;
        }
        if (cue == Cue.Ray || cue == Cue.HeavyRay || cue == Cue.Rush)
        {
            if (now < nextRay) return;
            nextRay = now + .045;
        }
        int index = (int)cue;
        if (index >= (int)Cue.Tension)
        {
            if (now < nextPhaseSound[index]) return;
            nextPhaseSound[index] = now + (cue == Cue.Slip || cue == Cue.Tension ? .095 : .045);
        }
        if (clips[index] != null)
            source.PlayOneShot(clips[index]);
    }
}
