using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The field follows the camera throughout the non-boss phases.
internal sealed class HeartbeatDefense
{
    readonly Transform pivot, field;
    readonly Camera camera;
    readonly ShieldAbility shield;
    readonly SpriteRenderer sky;
    readonly SpriteRenderer[] cells = new SpriteRenderer[44], traces = new SpriteRenderer[2];
    readonly RectTransform hud;
    readonly Image[] bars = new Image[20];
    readonly HeartHitEffect health;
    readonly Vector3[] starts, traceScales;
    readonly Color[] traceColors;
    int charge = -1;

    public HeartbeatDefense(Transform pivot, Camera camera, ShieldAbility shield, ScoreManager score)
    {
        this.pivot = pivot;
        this.camera = camera;
        this.shield = shield;
        health = shield.GetComponent<HeartHitEffect>();
        field = GameObject.Find("Heartbeat Defense")?.transform;
        var oldValue = score.scoreNumberText;
        var parent = oldValue.transform.parent;
        var oldLabel = parent.Find("Score")?.GetComponent<TMP_Text>();
        hud = parent.Find("Defense HUD") as RectTransform;
        if (!field || !hud)
        {
            Debug.LogWarning("Missing Heartbeat Defense or Canvas/Defense HUD.", pivot);
            return;
        }
        sky = field.Find("Blood Vessels")?.GetComponent<SpriteRenderer>();
        var group = field.Find("Blood Cells");
        if (group) cells = group.GetComponentsInChildren<SpriteRenderer>(true);
        traces[0] = field.Find("ECG Left")?.GetComponent<SpriteRenderer>();
        traces[1] = field.Find("ECG Right")?.GetComponent<SpriteRenderer>();
        // Keep ScoreManager's original single-line pink score in every phase.
        hud.Find("SCORE")?.gameObject.SetActive(false);
        hud.Find("Score Value")?.gameObject.SetActive(false);
        if (oldLabel) oldLabel.enabled = true;
        oldValue.enabled = true;
        var meter = hud.Find("Shield charge");
        if (meter) bars = meter.GetComponentsInChildren<Image>(true);
        starts = new Vector3[cells.Length];
        for (int i = 0; i < cells.Length; i++) starts[i] = cells[i].transform.localPosition;
        traceScales = new Vector3[2];
        traceColors = new Color[2];
        for (int i = 0; i < traces.Length; i++)
        {
            if (!traces[i]) continue;
            traceScales[i] = traces[i].transform.localScale;
            traceColors[i] = traces[i].color;
        }
        ShowHud(pivot.gameObject.activeInHierarchy);
    }


    public void Refresh(bool bossActive)
    {
        if (!camera || !field || starts == null) return;
        if (field.gameObject.activeSelf == bossActive) field.gameObject.SetActive(!bossActive);
        bool defending = !bossActive && pivot && pivot.gameObject.activeInHierarchy;
        if (defending != hudVisible) ShowHud(defending);
        if (bossActive) return;
        float t = Time.time;
        float height = camera.orthographicSize * 2;
        float width = height * camera.aspect;
        Vector3 center = camera.transform.position;
        center.z = pivot.position.z + 2;
        field.position = center;
        if (sky && sky.sprite)
        {
            float cover = Mathf.Max(width / 1280, height / 720);
            var size = sky.sprite.bounds.size;
            sky.transform.localScale = new Vector3(1280 * cover / size.x, 720 * cover / size.y, 1);
        }
        for (int i = 0; i < cells.Length; i++)
        {
            if (!cells[i]) continue;
            Vector3 pos = starts[i];
            pos.x += height * .018f * (Mathf.Sin(t * .48f + i) - Mathf.Sin(i));
            pos.y = Mathf.Repeat(pos.y + height * (.5f + t * (.009f + .002f * (i % 5))), height) - height * .5f;
            cells[i].transform.localPosition = pos;
            cells[i].transform.Rotate(0, 0, 12 * Time.deltaTime);
        }
        float beat = Mathf.Pow(.5f + .5f * Mathf.Cos(t * Mathf.PI * 2), 9);
        for (int i = 0; i < traces.Length; i++)
        {
            if (!traces[i]) continue;
            var scale = traceScales[i];
            scale.y *= .905f + .095f * beat;
            traces[i].transform.localScale = scale;
            var color = traceColors[i];
            color.a *= .64f + .36f * beat;
            traces[i].color = color;
        }
        if (!defending || !shield || !hud) return;
        bool alive = !health || health.RemainingLives > 0;
        if (hud.gameObject.activeSelf != alive) hud.gameObject.SetActive(alive);
        int level = Mathf.CeilToInt(shield.RemainingFraction * bars.Length);
        if (charge == level) return;
        charge = level;
        for (int i = 0; i < bars.Length; i++)
            if (bars[i]) bars[i].color = i >= level ? new Color32(75, 36, 81, 255) :
                level <= 4 ? new Color32(255, 62, 99, 255) : new Color32(255, 168, 219, 255);
    }

    bool hudVisible;
    void ShowHud(bool visible)
    {
        hudVisible = visible;
        if (hud) hud.gameObject.SetActive(visible);
    }
}
