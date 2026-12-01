using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Daima
{
    /// <summary>
    /// 把一组虚线小段合并到单个 Graphic：一次 OnPopulateMesh 画完，
    /// 用于替代“每个小段一个 Image”的拼法，减少顶点数与 Canvas 重建开销。
    /// 顶点数据可序列化，因此可以由编辑器构建器生成后保存进场景/预制体。
    /// </summary>
    public class DashedLineGraphic : MaskableGraphic
    {
        [System.Serializable]
        public struct Dash
        {
            public Vector2 bl, tl, tr, br;
            public Color32 color;
        }

        [SerializeField] List<Dash> dashes = new List<Dash>();

        public int DashCount { get { return dashes != null ? dashes.Count : 0; } }

        public void Add(Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br, Color color)
        {
            if (dashes == null) dashes = new List<Dash>();
            dashes.Add(new Dash { bl = bl, tl = tl, tr = tr, br = br, color = color });
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (dashes == null) return;

            for (int i = 0; i < dashes.Count; i++)
            {
                Dash d = dashes[i];
                int start = vh.currentVertCount;
                UIVertex v = UIVertex.simpleVert;
                v.color = d.color;

                v.position = d.bl; vh.AddVert(v);
                v.position = d.tl; vh.AddVert(v);
                v.position = d.tr; vh.AddVert(v);
                v.position = d.br; vh.AddVert(v);

                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start + 2, start + 3, start);
            }
        }
    }
}
