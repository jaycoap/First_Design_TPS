using UnityEngine;

/// <summary>
/// 발사 테스트용 표적. IDamageable을 구현해 피격 시 체력이 닳고, 0이 되면 파괴된다.
/// 아무 큐브에나 이 컴포넌트와 Collider를 붙이면 사격 대상이 된다.
/// </summary>
public class TargetDummy : MonoBehaviour, IDamageable, IRewindableExtra
{
    [SerializeField] private float maxHealth = 50f;
    [Tooltip("피격 시 잠깐 표시할 색(있으면 Renderer 색을 깜빡임)")]
    [SerializeField] private Color hitFlashColor = Color.red;
    [SerializeField] private float flashDuration = 0.08f;

    private float _health;
    private Renderer[] _renderers;   // 여러 조각으로 된 표적(과녁 원판 등)은 전부 함께 깜빡인다
    private Color[] _baseColors;
    private float _flashUntil;
    private bool _flashing;

    /// <summary>맞을 때마다 알린다(true = 이번 타격으로 부서짐). 홀로그램 과녁 같은 자체 연출이 쓴다.</summary>
    public event System.Action<bool> Damaged;

    private void Awake()
    {
        _health = maxHealth;

        // 색으로 깜빡일 수 있는 조각만 모은다. 발광 셰이더(홀로그램 등)는 색 속성이 없어서
        // material.color를 건드리면 맞을 때마다 에러가 난다 — 그런 표적은 Damaged로 스스로 연출한다.
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var m = r.sharedMaterial;
            if (m != null && (m.HasProperty("_BaseColor") || m.HasProperty("_Color"))) list.Add(r);
        }
        _renderers = list.ToArray();
        _baseColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].material.color;
    }

    private void Update()
    {
        if (!_flashing || Time.time < _flashUntil) return;
        _flashing = false;
        for (int i = 0; i < _renderers.Length; i++)
            if (_renderers[i] != null) _renderers[i].material.color = _baseColors[i];
    }

    /// <summary>
    /// 체력을 바꾼다(코드로 표적을 만들 때 쓴다). Awake에서 이미 채워졌더라도 다시 맞춘다.
    /// 튜토리얼의 협공 단계처럼 <b>부술 수 없어야 하는</b> 표적도 여기서 만든다.
    /// </summary>
    public void SetMaxHealthForTutorial(float value)
    {
        maxHealth = Mathf.Max(1f, value);
        _health = maxHealth;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal)
    {
        if (_health <= 0f) return;   // 이미 부서졌다(같은 프레임에 여러 발이 맞은 경우)
        _health -= amount;

        foreach (var r in _renderers)
            if (r != null) r.material.color = hitFlashColor;
        _flashUntil = Time.time + flashDuration;
        _flashing = true;

        bool destroyed = _health <= 0f;
        Damaged?.Invoke(destroyed);
        if (destroyed) Destroy(gameObject);
    }

    // ---------- 시간역행(TimeRewindable) 연동: 체력도 과거 값으로 복원 ----------
    // (파괴된 표적은 되살아나지 않음 — 보스는 Destroy 대신 사망 연출을 쓰면 완전 복원 가능)

    public float CaptureRewindExtra() => _health;

    public void ApplyRewindExtra(float value) => _health = Mathf.Min(value, maxHealth);
}
