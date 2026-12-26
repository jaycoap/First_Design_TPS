using UnityEngine;

/// <summary>적이 벗어나지 않아야 할 구역 — 보스 씬의 아레나 벽, 행성 맵의 방.</summary>
public interface IArea
{
    /// <summary>구역 밖이면 margin만큼 안쪽의 가장 가까운 점, 이미 안이면 그대로.</summary>
    Vector3 ClampedInside(Vector3 worldPoint, float margin);
}
