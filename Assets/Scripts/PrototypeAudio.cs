using UnityEngine;

/// <summary>The HTML prototype's synthesized effects, rendered to local WAV assets.</summary>
public static class PrototypeAudio
{
    public enum Cue { Block, Shield, Hit, Bounce, Warning, Beam, Unlock, Dodge, Over }

    private static readonly string[] Names =
        { "block", "shield", "hit", "bounce", "warning", "beam", "unlock", "dodge", "over" };
    private static AudioClip[] clips;
    private static AudioSource source;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        clips = null;
        source = null;
    }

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
            clips = new AudioClip[Names.Length];
            for (int i = 0; i < Names.Length; i++)
                clips[i] = Resources.Load<AudioClip>("PrototypeAudio/" + Names[i]);
        }

        int index = (int)cue;
        if (clips[index] != null)
            source.PlayOneShot(clips[index]);
    }
}
