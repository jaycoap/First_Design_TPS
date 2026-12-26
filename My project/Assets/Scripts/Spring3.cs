using UnityEngine;

/// <summary>
/// 감쇠 스프링 세 축. 툭 치면(<see cref="Kick"/>) 튀었다가 제자리로 돌아온다 — 피격 움찔, 반동, 착지 출렁임에 쓴다.
/// 프레임이 떨어져도 튀지 않게 잘게 나눠 셈한다.
/// </summary>
public struct Spring3
{
    public Vector3 x, v;

    public void Kick(Vector3 impulse) => v += impulse;

    /// <param name="hz">1초에 몇 번 흔들리는 빠르기인가</param>
    /// <param name="damping">1이면 흔들림 없이 돌아오고, 작을수록 여러 번 출렁인다</param>
    public Vector3 Step(float dt, float hz, float damping, Vector3 goal = default)
    {
        float w = hz * Mathf.PI * 2f;
        int n = Mathf.Clamp(Mathf.CeilToInt(dt * w * 2.5f), 1, 8);
        float h = Mathf.Min(dt, 0.1f) / n;
        for (int i = 0; i < n; i++)
        {
            v += ((goal - x) * w * w - v * 2f * damping * w) * h;
            x += v * h;
        }
        return x;
    }

    public void Reset() { x = v = Vector3.zero; }
}
