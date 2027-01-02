using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class HeartStorySetup
{
    const string Art = "Assets/Sprites/Story/OneLastBeat.png";

    [MenuItem("Tools/Heart Attack/Preview memories in Play Mode %&#k")]
    static void Preview()
    {
        var story = Object.FindAnyObjectByType<HeartStory>();
        if (!Application.isPlaying || !story || !story.isActiveAndEnabled || story.Showing || Time.timeScale == 0f)
        {
            Debug.Log("Enable Story and finish the opening in Play Mode to preview memories.");
            return;
        }
        story.StartCoroutine(PreviewSequence(story));
    }

    static System.Collections.IEnumerator PreviewSequence(HeartStory story)
    {
        for (int i=0; i<5 && story && story.isActiveAndEnabled; i++)
            yield return story.AfterVictory(i);
    }

    [MenuItem("Tools/Heart Attack/Add Story to Main Scene %&#j")]
    static void Install()
    {
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != "Assets/Scenes/Main Scene.unity")
        {
            Debug.LogWarning("Open Main Scene in Edit Mode first.");
            return;
        }
        var existing = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Story");
        if (existing) { Selection.activeGameObject = existing; return; }
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 2048;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(Art);
        var heartSprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/HeartWhite 1.png").OfType<Sprite>().FirstOrDefault();
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
        if (!atlas || !heartSprite || !font) { Debug.LogError($"Story references: atlas {atlas}, heart {heartSprite}, font {font}"); return; }

        var root = new GameObject("Story");
        var story = root.AddComponent<HeartStory>();
        var canvas = new GameObject("Story Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvas.transform.SetParent(root.transform, false);
        story.screen = canvas.GetComponent<CanvasGroup>();
        var view = canvas.GetComponent<Canvas>();
        view.renderMode = RenderMode.ScreenSpaceOverlay;
        view.sortingOrder = 32760;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1152,648);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        RectTransform Box(Transform parent,string label,float x0,float y0,float x1,float y1)
        {
            var r = new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent,false);
            r.anchorMin = new Vector2(x0,y0); r.anchorMax = new Vector2(x1,y1);
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }
        Image Paint(RectTransform r, Color color)
        {
            var im = r.gameObject.AddComponent<Image>();
            im.raycastTarget = false;
            im.color = color;
            return im;
        }
        var pink = new Color32(255,101,160,255);
        var cream = new Color32(255,243,231,255);
        var ink = new Color32(16,10,33,246);
        TMP_Text Label(Transform parent,string label,float left,float bottom,float right,float top,int size,Color color,TextAlignmentOptions align)
        {
            var r = Box(parent,label,left,bottom,right,top);
            var tmp = r.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.raycastTarget = false; tmp.font = font;
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 13; tmp.fontSizeMax = size;
            tmp.fontSize = size; tmp.color = color; tmp.alignment = align;
            tmp.fontStyle = label == "Dialogue" ? FontStyles.Normal : FontStyles.Bold;
            tmp.text = "";
            return tmp;
        }
        var parent = canvas.transform;
        story.picture = Box(parent,"Memory artwork",0,0,1,1).gameObject.AddComponent<RawImage>();
        story.picture.texture = atlas;
        story.picture.raycastTarget = false;
        var focus = Box(parent,"Guardian",.5f,.605f,.5f,.605f);
        story.thread = Paint(Box(focus,"Pulse line",.5f,.5f,.5f,.5f),new Color32(238,74,135,180));
        story.thread.rectTransform.sizeDelta = new Vector2(720,3);
        story.heart = Paint(Box(focus,"Heart",.5f,.5f,.5f,.5f),pink);
        story.heart.sprite = heartSprite;
        story.heart.preserveAspect = true;
        story.heart.rectTransform.sizeDelta = new Vector2(94,94);
        story.sparks = new Image[36];
        var dust = Box(focus,"Light particles",.5f,.5f,.5f,.5f);
        for(int i=0;i<story.sparks.Length;i++)
        {
            var star = Paint(Box(dust,$"Light {i+1:00}",.5f,.5f,.5f,.5f), i%4==0 ? cream : pink);
            star.rectTransform.sizeDelta = Vector2.one*(3+i%4);
            story.sparks[i] = star;
        }
        Paint(Box(parent,"Chapter strip",0,.912f,1,1),new Color32(16,10,33,208));
        story.section = Label(parent,"Chapter",.045f,.912f,.65f,1,19,cream,TextAlignmentOptions.MidlineLeft);
        story.hint = Label(parent,"Skip",.66f,.912f,.954f,1,16,cream,TextAlignmentOptions.MidlineRight);
        var panel = Box(parent,"Dialogue panel",0,0,1,.286f);
        story.shade = Paint(panel,ink);
        Paint(Box(panel,"Rose accent",.043f,.28f,.047f,.84f),pink);
        story.speaker = Label(panel,"Speaker",.067f,.66f,.968f,.91f,21,pink,TextAlignmentOptions.MidlineLeft);
        story.words = Label(panel,"Dialogue",.067f,.24f,.96f,.67f,30,cream,TextAlignmentOptions.MidlineLeft);
        story.prompt = Label(panel,"Continue",.30f,.028f,.956f,.245f,18,pink,TextAlignmentOptions.MidlineRight);
        story.flash = Paint(Box(parent,"Sunrise",0,0,1,1),Color.clear);
        story.pulse = root.AddComponent<AudioSource>();
        story.pulse.playOnAwake = false;
        story.pulse.spatialBlend = 0;
        story.pulse.ignoreListenerPause = true;
        canvas.SetActive(false);
        root.transform.SetAsFirstSibling();
        Undo.RegisterCreatedObjectUndo(root,"Create Story");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log("Story assembled in Main Scene.");
    }
}
