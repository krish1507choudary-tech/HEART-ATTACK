using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Free dodging against wide cannons and crossing spears.</summary>
public class HeartstormPhase : MonoBehaviour
{
    [Header("Authored Scene Objects")]
    public Transform heart;
    public HeartHitEffect heartHealth;
    public HeartMouseControl normalMouseMovement;
    public GameObject arena;
    public GameObject phaseTitle;
    public Transform boundsMin;
    public Transform boundsMax;
    public HeartstormAttack[] cannons;
    public HeartstormAttack[] spears;

    [Header("Encounter")]
    [Min(3f)] public float duration = 14f;
    [Min(0.5f)] public float cannonInterval = 1.65f;
    [Min(0.5f)] public float spearInterval = 1.8f;
    [Min(1f)] public float heartMoveSpeed = 9f;
    [Min(0f)] public float hitGracePeriod = 0.8f;
    [Min(0)] public int cannonDodgePoints = 25;
    [Min(0)] public int spearDodgePoints = 10;

    public bool IsRunning { get; private set; }
    public Rect PlayBounds => Rect.MinMaxRect(boundsMin.position.x, boundsMin.position.y,
        boundsMax.position.x, boundsMax.position.y);
    private Camera gameplayCamera;
    private HeartTrail trail;
    private float hitTimer;
    private int cannonIndex;
    private int spearIndex;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();

    private void Awake()
    {
        gameplayCamera = Camera.main;
        if (arena != null) arena.SetActive(false);
        if (phaseTitle != null) phaseTitle.SetActive(false);
    }

    public IEnumerator Play()
    {
        if (!Configured()) { Debug.LogError("Heartstorm needs its saved heart, bounds and attack objects.", this); yield break; }
        if (normalMouseMovement != null) normalMouseMovement.enabled = false;
        IsRunning = true;
        hitTimer = 0f;
        cannonIndex = 0;
        spearIndex = 0;
        arena.SetActive(true);
        if (phaseTitle != null) phaseTitle.SetActive(true);
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) trail.Emitting = true;
        foreach (HeartstormAttack attack in cannons) attack.ResetAttack();
        foreach (HeartstormAttack attack in spears) attack.ResetAttack();
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        float elapsed = 0f, cannonTimer = 1.1f, spearTimer = 2f;
        while (Alive() && (elapsed < duration || AttacksActive()))
        {
            elapsed += Time.deltaTime;
            if (phaseTitle != null && elapsed > 1.8f) phaseTitle.SetActive(false);
            if (elapsed < duration)
            {
                cannonTimer -= Time.deltaTime;
                spearTimer -= Time.deltaTime;
                if (cannonTimer <= 0f) { StartNext(cannons, ref cannonIndex); cannonTimer = cannonInterval; }
                if (spearTimer <= 0f) { StartNext(spears, ref spearIndex); spearTimer = spearInterval; }
            }
            yield return null;
        }
        Finish();
    }

    private bool Configured()
    {
        if (heart == null || heartHealth == null || arena == null || gameplayCamera == null ||
            boundsMin == null || boundsMax == null || cannons == null || cannons.Length == 0 ||
            spears == null || spears.Length == 0) return false;
        foreach (HeartstormAttack attack in cannons) if (attack == null || !attack.Configured()) return false;
        foreach (HeartstormAttack attack in spears) if (attack == null || !attack.Configured()) return false;
        return true;
    }

    private void Update()
    {
        if (!IsRunning || !Alive() || Time.timeScale == 0f) return;
        hitTimer = Mathf.Max(0f, hitTimer - Time.deltaTime);
        Vector3 pointer = gameplayCamera.ScreenToWorldPoint(new Vector3(Input.mousePosition.x,
            Input.mousePosition.y, gameplayCamera.WorldToScreenPoint(heart.position).z));
        Rect area = PlayBounds;
        pointer.x = Mathf.Clamp(pointer.x, area.xMin + 0.7f, area.xMax - 0.7f);
        pointer.y = Mathf.Clamp(pointer.y, area.yMin + 0.7f, area.yMax - 0.7f);
        pointer.z = heart.position.z;
        heart.position = Vector3.Lerp(heart.position, pointer, 1f - Mathf.Exp(-heartMoveSpeed * Time.deltaTime));
    }

    private void StartNext(HeartstormAttack[] attacks, ref int index)
    {
        for (int i = 0; i < attacks.Length; i++)
        {
            HeartstormAttack attack = attacks[index++ % attacks.Length];
            if (attack.IsBusy) continue;
            attack.Begin(this, heart.position);
            return;
        }
    }

    private bool AttacksActive()
    {
        foreach (HeartstormAttack attack in cannons) if (attack.IsBusy) return true;
        foreach (HeartstormAttack attack in spears) if (attack.IsBusy) return true;
        return false;
    }

    public bool TouchesHeart(Vector2 center, Vector2 size, float angle)
    {
        overlaps.Clear();
        Physics2D.OverlapBox(center, size, angle, new ContactFilter2D { useTriggers = true }, overlaps);
        foreach (Collider2D hit in overlaps)
            if (hit.CompareTag("Heart") && hit.GetComponentInParent<HeartHitEffect>() == heartHealth) return true;
        return false;
    }

    public void HitHeart()
    {
        if (!IsRunning || !Alive() || hitTimer > 0f) return;
        hitTimer = hitGracePeriod;
        heartHealth.PlayHitEffect();
    }

    public void Dodged(bool spear)
    {
        if (!IsRunning || !Alive()) return;
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(spear ? spearDodgePoints : cannonDodgePoints);
        PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
    }

    private bool Alive() { return heartHealth != null && heartHealth.RemainingLives > 0; }
    private void Finish()
    {
        IsRunning = false;
        if (cannons != null) foreach (HeartstormAttack attack in cannons) if (attack != null) attack.ResetAttack();
        if (spears != null) foreach (HeartstormAttack attack in spears) if (attack != null) attack.ResetAttack();
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (phaseTitle != null) phaseTitle.SetActive(false);
        if (arena != null) arena.SetActive(false);
    }
    private void OnDisable() { Finish(); }
}
