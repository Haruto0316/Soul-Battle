#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using UnityEngine;

namespace Soul
{
    // Hidden players have no IMGUI repaint. Reuse the HUD layout in its 1280x720 design space.
    sealed partial class CourseHud
    {
        static Material previewSurface;

        public void DrawOffscreen()
        {
            scale = 1;
            left = top = 0;
            mouse = new Vector2(-1, -1);
            previewSurface = new Material(Resources.Load<Shader>("Energy"));
            try { DrawPanels(); }
            finally
            {
                Object.Destroy(previewSurface);
                previewSurface = null;
            }
        }

        void PreviewText(float x, float y, float w, float h, string text, int size, int rgb, TextAnchor align, bool bold)
        {
            if (string.IsNullOrEmpty(text)) return;
            using var generator = new TextGenerator();
            generator.Populate(text, new TextGenerationSettings {
                font = font, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                scaleFactor = 1, lineSpacing = 1, pivot = new Vector2(0, 1), color = Tint(rgb),
                generationExtents = new Vector2(w,h), textAnchor = align, richText = false,
                verticalOverflow = VerticalWrapMode.Overflow, horizontalOverflow = HorizontalWrapMode.Overflow
            });
            font.material.SetPass(0);
            var verts = generator.verts;
            GL.Begin(GL.QUADS);
            foreach (var v in verts)
            {
                GL.Color(v.color);
                GL.TexCoord2(v.uv0.x, v.uv0.y);
                GL.Vertex3(v.position.x+x, y-v.position.y, 0);
            }
            GL.End();
        }
    }
}
#endif
