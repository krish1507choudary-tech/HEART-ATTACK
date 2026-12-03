using UnityEngine;

public class HeartCursor : MonoBehaviour
{
    public Texture2D cursorImage;

    void Start()
    {
        Cursor.SetCursor(cursorImage,
            new Vector2(cursorImage.width / 2f, cursorImage.height / 2f),
            CursorMode.Auto);
    }
}