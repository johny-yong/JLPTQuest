using UnityEngine;

public class RyuSpriteComparison : MonoBehaviour
{
    [System.Serializable]
    public class Row
    {
        public string label;
        public Sprite[] frames;
    }
    public Row[] variants;
    [System.Serializable]
    public class Sequence
    {
        public string name;
        public Row[] rows;
        public float fps;
    }
    public Sequence[] sequences;
    private int selected;
    private bool HasSequences => sequences != null && sequences.Length > 0;
    private float phase;
    private float speed = 1f;
    private bool playing = true;

    void Update()
    {
        if (playing) phase = Mathf.Repeat(phase + Time.unscaledDeltaTime * speed * (HasSequences ? sequences[selected].fps / 8f : 1f), 1f);
    }

    void OnGUI()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(playing ? "Pause" : "Play")) playing = !playing;
        if (GUILayout.Button("Previous")) Step(-1);
        if (GUILayout.Button("Next")) Step(1);
        if (GUILayout.Button("0.25x / 1x")) speed = speed == 1f ? 0.25f : 1f;
        GUILayout.EndHorizontal();
        if (HasSequences)
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < sequences.Length; i++)
                if (GUILayout.Button(sequences[i].name)) { selected = i; phase = 0f; }
            GUILayout.EndHorizontal();
        }
        Row[] rows = HasSequences ? sequences[selected].rows : variants;
        float width = Screen.width / 2f;
        float height = (Screen.height - 68f) / 2f;
        for (int i = 0; i < rows.Length; i++)
        {
            Row row = rows[i];
            int index = Mathf.FloorToInt(phase * row.frames.Length);
            Sprite sprite = row.frames[index];
            Rect uv = sprite.rect;
            Texture texture = sprite.texture;
            float side = Mathf.Min(width, height - 26f);
            float x = i % 2 * width, y = 68f + i / 2 * height;
            GUI.Label(new Rect(x, y, width, 24), row.label + "   " + (index + 1));
            float aspect = uv.width / uv.height;
            float w = side * Mathf.Min(1f, aspect), h = side / Mathf.Max(1f, aspect);
            GUI.DrawTextureWithTexCoords(new Rect(x + (width-w)/2, y+24+(side-h)/2, w, h), texture,
                new Rect(uv.x/texture.width, uv.y/texture.height, uv.width/texture.width, uv.height/texture.height));
        }
    }

    void Step(int direction)
    {
        playing = false;
        phase = Mathf.Repeat((Mathf.FloorToInt(phase * 16) + direction) / 16f, 1f);
    }
}
