using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Heart Attack/Heart Boss Wave")]
public sealed class HeartBossWave : MonoBehaviour
{
    public enum Pattern
    {
        GoldenRain, StickyFloor, PinchPoint, SoftTrap, FullBlock,
        SplitClot, Embolus, TwinClots, RushHour, BloodBurst,
        MissedBeat, StaticShock, DoublePulse, OffBeat, HeartFlutter,
        AirHunger, TwinShadows, Blackout, NightHunt, LastBreath,
        FadingPulse, Constriction, ShortCircuit, ShockTherapy, Flatline
    }

    public Pattern attack;
    [TextArea(2, 2)] public string taunt;
    [Min(1), Tooltip("Shots required to clear this wave. Each shot still awards five points.")]
    public int hitPoints = 40;
    [Range(0.7f, 1.25f), Tooltip("Enemy clock only. 1 uses the original timing. Player controls are unchanged.")]
    public float tempo = 1f;
    [Min(0f)] public float firstAttackDelay = .32f;
    public bool restoreLifeOnClear = true;

    public int Health => Mathf.Max(1, hitPoints);
}
