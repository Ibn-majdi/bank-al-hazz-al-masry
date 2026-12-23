using UnityEngine;
using UnityEngine.UI;

namespace BankAlHazz.UI
{
    /// <summary>
    /// Bends one line of text along a circle, for ribbons. Every corner of every
    /// letter is moved, so joined Arabic letters stay joined. The letters are
    /// centred by their real shape, not by the font's tall line.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public class ArcText : BaseMeshEffect
    {
        public float Radius;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            UIVertex v = default(UIVertex);
            float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                left = Mathf.Min(left, v.position.x); right = Mathf.Max(right, v.position.x);
                low = Mathf.Min(low, v.position.y); high = Mathf.Max(high, v.position.y);
            }
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float angle = (v.position.x - (left + right) / 2) / Radius, r = Radius + v.position.y - (low + high) / 2;
                v.position = new Vector3(Mathf.Sin(angle) * r, Mathf.Cos(angle) * r - Radius, v.position.z);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
