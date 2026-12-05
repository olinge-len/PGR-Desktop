using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    // Fade the poster itself so that the light behind it shows through the left edge.
    internal sealed class ShopPosterImage : RawImage
    {
        private static readonly float[] Stops = { 0f, 0.10f, 0.29f, 1f };
        private static readonly float[] Opacity = { 0f, 0.28f, 1f, 1f };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = GetPixelAdjustedRect();
            var uv = uvRect;
            for (var i = 0; i < Stops.Length; i++)
            {
                var x = Mathf.Lerp(area.xMin, area.xMax, Stops[i]);
                var u = Mathf.Lerp(uv.xMin, uv.xMax, Stops[i]);
                var tint = color;
                tint.a *= Opacity[i];
                mesh.AddVert(new Vector3(x, area.yMin), tint, new Vector2(u, uv.yMin));
                mesh.AddVert(new Vector3(x, area.yMax), tint, new Vector2(u, uv.yMax));
                if (i > 0)
                {
                    var first = (i - 1) * 2;
                    mesh.AddTriangle(first, first + 1, first + 3);
                    mesh.AddTriangle(first + 3, first + 2, first);
                }
            }
        }
    }
}
