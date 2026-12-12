using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BallBase : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    [SerializeField] protected float maxHP = 100f;
    [SerializeField] protected float currentHP;
    [SerializeField] protected float baseDamage = 15f;
    [SerializeField] protected float moveSpeed = 12f;
    [SerializeField] protected int teamId;
    [SerializeField] private float wallPerturbationDegrees = 3f;
    [SerializeField] private float hitCooldown = 0.08f;
    [SerializeField] private Vector3 initialDirection = new Vector3(1f, 0f, 0.6f);
    [SerializeField] private bool launchOnStart = true;
    [SerializeField] protected bool debugCombatLogs = true;

    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float BaseDamage => baseDamage;
    public float MoveSpeed => GetCurrentMoveSpeed();
    public int TeamId => teamId;
    public bool IsLaunched => isLaunched;
    public bool IsDefeated => isDefeated;
    public bool IsFrozen => freezeTimer > 0f;

    public event Action<float, float> OnHealthChanged;
    public event Action<float, Vector3> OnDamageTaken;
    public event Action<BallBase> OnBallDefeated;

    protected Rigidbody rb;
    protected MeshRenderer cachedRenderer;
    private MaterialPropertyBlock propertyBlock;
    private Color originalBaseColor = Color.white;
    private readonly Dictionary<BallBase, float> lastHitTimes = new();
    private bool isLaunched;
    private bool isDefeated;
    private float freezeTimer;
    private Vector3 preFreezeDirection = Vector3.forward;

    protected virtual void Reset()
    {
        rb = GetComponent<Rigidbody>();
        currentHP = maxHP;
        ConfigureRigidbody();
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
        cachedRenderer = GetComponent<MeshRenderer>();
        propertyBlock = new MaterialPropertyBlock();
        if (cachedRenderer != null && cachedRenderer.sharedMaterial != null && cachedRenderer.sharedMaterial.HasProperty(BaseColorId))
        {
            originalBaseColor = cachedRenderer.sharedMaterial.GetColor(BaseColorId);
        }

        currentHP = maxHP;
        ConfigureRigidbody();
    }

    protected virtual void Start()
    {
        OnHealthChanged?.Invoke(currentHP, maxHP);

        if (launchOnStart)
        {
            Launch(initialDirection);
        }
    }

    public void SetTeam(int id)
    {
        teamId = id;
    }

    public void SetLaunchOnStart(bool value)
    {
        launchOnStart = value;
    }

    public virtual void ResetForRound(Vector3 position)
    {
        transform.position = position;
        currentHP = maxHP;
        isDefeated = false;
        isLaunched = false;
        ClearFreeze(false);
        lastHitTimes.Clear();

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        gameObject.SetActive(true);
        OnHealthChanged?.Invoke(currentHP, maxHP);
    }

    public void Launch(Vector3 direction)
    {
        if (isDefeated)
        {
            return;
        }

        Vector3 horizontal = NormalizeHorizontal(direction);
        preFreezeDirection = horizontal;
        isLaunched = true;

        if (!IsFrozen)
        {
            rb.linearVelocity = horizontal * GetCurrentMoveSpeed();
        }
    }

    public void SetDirection(Vector3 direction)
    {
        if (isDefeated || !isLaunched)
        {
            return;
        }

        Vector3 horizontal = NormalizeHorizontal(direction);
        preFreezeDirection = horizontal;

        if (!IsFrozen && rb != null)
        {
            rb.linearVelocity = horizontal * GetCurrentMoveSpeed();
        }
    }

    public void StopMovement()
    {
        isLaunched = false;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    public void ApplyFreeze(float duration)
    {
        if (isDefeated || duration <= 0f)
        {
            return;
        }

        if (!IsFrozen && rb != null)
        {
            Vector3 current = rb.linearVelocity;
            current.y = 0f;
            if (current.sqrMagnitude >= 0.0001f)
            {
                preFreezeDirection = current.normalized;
            }

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.constraints = RigidbodyConstraints.FreezePosition | RigidbodyConstraints.FreezeRotation;
            ApplyColorTint(Color.Lerp(GetActiveBaseColor(), new Color(0.45f, 0.92f, 1f, 1f), 0.65f));
        }

        freezeTimer = Mathf.Max(freezeTimer, duration);

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] frozen for {duration:F1}s");
        }
    }

    public void NotifyExternalHit(BallBase enemy, float damageDealt)
    {
        if (!isDefeated && enemy != null && damageDealt > 0f)
        {
            OnHitEnemy(enemy, damageDealt);
        }
    }

    public float TakeDamage(float amount, Vector3 hitPoint, BallBase attacker = null, bool triggerOnTakeHit = true)
    {
        if (isDefeated || amount <= 0f)
        {
            return 0f;
        }

        float applied = Mathf.Min(amount, currentHP);
        currentHP -= applied;

        if (debugCombatLogs)
        {
            string source = attacker != null ? attacker.name : "Unknown";
            Debug.Log($"[{name}] took {applied:F1} dmg from {source} ({currentHP:F1}/{maxHP:F1} HP)");
        }

        OnDamageTaken?.Invoke(applied, hitPoint);
        OnHealthChanged?.Invoke(currentHP, maxHP);

        if (triggerOnTakeHit && attacker != null && !attacker.isDefeated)
        {
            OnTakeHit(attacker, applied);
        }

        if (currentHP <= 0f)
        {
            isDefeated = true;
            ClearFreeze(false);
            StopMovement();

            if (debugCombatLogs)
            {
                Debug.Log($"[{name}] defeated.");
            }

            OnBallDefeated?.Invoke(this);
            gameObject.SetActive(false);
        }

        return applied;
    }

    public float Heal(float amount)
    {
        if (isDefeated || amount <= 0f || currentHP >= maxHP)
        {
            return 0f;
        }

        float healed = Mathf.Min(amount, maxHP - currentHP);
        currentHP += healed;

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] healed +{healed:F1} ({currentHP:F1}/{maxHP:F1} HP)");
        }

        OnHealthChanged?.Invoke(currentHP, maxHP);
        return healed;
    }

    protected virtual float ModifyOutgoingDamage(float baseDmg)
    {
        return baseDmg;
    }

    protected virtual void OnHitEnemy(BallBase enemy, float damageDealt)
    {
    }

    protected virtual void OnTakeHit(BallBase attacker, float incomingDamage)
    {
    }

    protected virtual float GetCurrentMoveSpeed()
    {
        return moveSpeed;
    }

    protected virtual Color GetActiveBaseColor()
    {
        return originalBaseColor;
    }

    protected void ApplyColorTint(Color color)
    {
        if (cachedRenderer == null)
        {
            return;
        }

        propertyBlock ??= new MaterialPropertyBlock();
        cachedRenderer.GetPropertyBlock(propertyBlock);
        propertyBlock.SetColor(BaseColorId, color);
        cachedRenderer.SetPropertyBlock(propertyBlock);
    }

    protected void RefreshVisualColor()
    {
        if (IsFrozen)
        {
            ApplyColorTint(Color.Lerp(GetActiveBaseColor(), new Color(0.45f, 0.92f, 1f, 1f), 0.65f));
        }
        else
        {
            ApplyColorTint(GetActiveBaseColor());
        }
    }

    protected BallBase FindNearestEnemy()
    {
        BallBase[] balls = FindObjectsByType<BallBase>(FindObjectsSortMode.None);
        BallBase nearest = null;
        float bestSqr = float.MaxValue;
        Vector3 selfPos = transform.position;

        for (int i = 0; i < balls.Length; i++)
        {
            BallBase candidate = balls[i];
            if (candidate == null || candidate == this || candidate.isDefeated || candidate.teamId == teamId || !candidate.gameObject.activeInHierarchy)
            {
                continue;
            }

            float sqr = (candidate.transform.position - selfPos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                nearest = candidate;
            }
        }

        return nearest;
    }

    protected virtual void FixedUpdate()
    {
        if (!isLaunched || isDefeated)
        {
            return;
        }

        if (freezeTimer > 0f)
        {
            freezeTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = Vector3.zero;
            if (freezeTimer <= 0f)
            {
                ClearFreeze(true);
            }
            return;
        }

        Vector3 horizontal = rb.linearVelocity;
        horizontal.y = 0f;

        if (horizontal.sqrMagnitude < 0.0001f)
        {
            horizontal = Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), Vector3.up) * Vector3.forward;
        }

        Vector3 dir = horizontal.normalized;
        preFreezeDirection = dir;
        rb.linearVelocity = dir * GetCurrentMoveSpeed();
    }

    protected virtual void OnCollisionEnter(Collision col)
    {
        if (!isLaunched || isDefeated)
        {
            return;
        }

        if (col.gameObject.CompareTag("Wall"))
        {
            if (!IsFrozen)
            {
                HandleWallBounce(col);
            }
            return;
        }

        if (col.gameObject.TryGetComponent(out BallBase enemy))
        {
            HandleBallCollision(enemy, col);
        }
    }

    private void ClearFreeze(bool resumeVelocity)
    {
        bool wasFrozen = freezeTimer > 0f;
        freezeTimer = 0f;

        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints.FreezePositionY;
            if (resumeVelocity && wasFrozen && isLaunched && !isDefeated)
            {
                rb.linearVelocity = preFreezeDirection * GetCurrentMoveSpeed();
            }
        }

        ApplyColorTint(GetActiveBaseColor());
    }

    private void HandleBallCollision(BallBase enemy, Collision col)
    {
        if (enemy == null || enemy == this || enemy.isDefeated || enemy.teamId == teamId || IsFrozen)
        {
            return;
        }

        float now = Time.time;
        if (lastHitTimes.TryGetValue(enemy, out float lastHit) && now - lastHit < hitCooldown)
        {
            return;
        }

        lastHitTimes[enemy] = now;
        Vector3 hitPoint = col.contactCount > 0
            ? col.GetContact(0).point
            : (transform.position + enemy.transform.position) * 0.5f;

        float damage = ModifyOutgoingDamage(baseDamage);
        float dealt = enemy.TakeDamage(damage, hitPoint, this, true);
        if (dealt > 0f && !isDefeated)
        {
            OnHitEnemy(enemy, dealt);
        }
    }

    private void HandleWallBounce(Collision col)
    {
        Vector3 horizontal = rb.linearVelocity;
        horizontal.y = 0f;
        if (horizontal.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float speed = GetCurrentMoveSpeed();
        float offset = UnityEngine.Random.Range(-wallPerturbationDegrees, wallPerturbationDegrees);

        if (col.contactCount > 0)
        {
            Vector3 normal = col.GetContact(0).normal;
            normal.y = 0f;
            if (normal.sqrMagnitude > 0.0001f)
            {
                normal.Normalize();
                if (Vector3.Dot(horizontal, normal) < 0f)
                {
                    horizontal = Vector3.Reflect(horizontal, normal);
                }

                Vector3 perturbed = Quaternion.AngleAxis(offset, Vector3.up) * horizontal;
                if (Vector3.Dot(perturbed, normal) <= 0f)
                {
                    float safeOffset = Mathf.Approximately(offset, 0f) ? wallPerturbationDegrees : -offset;
                    perturbed = Quaternion.AngleAxis(safeOffset, Vector3.up) * horizontal;
                    if (Vector3.Dot(perturbed, normal) <= 0f)
                    {
                        perturbed = Quaternion.AngleAxis(-safeOffset, Vector3.up) * horizontal;
                    }
                }

                rb.linearVelocity = perturbed.normalized * speed;
                return;
            }
        }

        Vector3 fallback = Quaternion.AngleAxis(offset, Vector3.up) * horizontal;
        rb.linearVelocity = fallback.normalized * speed;
    }

    private static Vector3 NormalizeHorizontal(Vector3 direction)
    {
        Vector3 horizontal = new Vector3(direction.x, 0f, direction.z);
        return horizontal.sqrMagnitude < 0.0001f ? Vector3.forward : horizontal.normalized;
    }

    private void ConfigureRigidbody()
    {
        if (rb == null)
        {
            return;
        }

        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.constraints = RigidbodyConstraints.FreezePositionY;
    }
}
