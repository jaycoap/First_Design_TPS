using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI 글자·이미지에 위→아래 그라데이션을 입힌다(레거시 Text에는 그라데이션 기능이 없다).
/// 테두리(Outline)와 함께 쓸 때는 이 컴포넌트를 <b>먼저</b> 붙여야 한다 — 효과는 붙인 순서대로
/// 적용되므로, 나중에 붙이면 테두리 복사본까지 그라데이션으로 물든다.
/// </summary>
public class UIGradient : BaseMeshEffect
{
    public Color top = Color.white;
    public Color bottom = Color.gray;

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;

        var v = new UIVertex();
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            min = Mathf.Min(min, v.position.y);
            max = Mathf.Max(max, v.position.y);
        }
        float span = Mathf.Max(1e-4f, max - min);

        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            Color g = Color.Lerp(bottom, top, (v.position.y - min) / span);
            v.color = (Color32)(g * (Color)v.color);
            vh.SetUIVertex(v, i);
        }
    }
}
