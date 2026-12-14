using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Rigidbody))]
public class BallBase : MonoBehaviour
{
    private const float ImmunityRingY = 0.22f;
    private const float ImmunityRingBaseScale = 0.68f;
    private const float ImmunityRingPulseAmplitude = 0.04f;
    private const float ImmunityRingPulseSpeed = 18f;
    private const int IceCageSides = 6;
    private const float IceCageRadius = 0.64f;
    private const float IceCageBarHeight = 1.12f;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color FrozenTintColor = new Color(0.45f, 0.92f, 1f, 1f);
    private static readonly Color RootedTintColor = new Color(0.28f, 0.86f, 1f, 1f);
    private static readonly Color IceCageBarColor = new Color(0.58f, 0.94f, 1f, 1f);
    private static readonly Color IceCageRimColor = new Color(0.82f, 0.98f, 1f, 0.95f);
    private static readonly Color ImmunityTintColor = new Color(1f, 0.96f, 0.72f, 1f);
    private static readonly Color ImmunityRingColor = new Color(1f, 0.95f, 0.58f, 0.95f);
    private static readonly Quaternion FlatRingRotation = Quaternion.Euler(90f, 0f, 0f);
    private static readonly Vector3[] IceCageHexPoints = BuildHexRing(IceCageSides, IceCageRadius);
    private static Material sharedIceCageMaterial;

    [SerializeField] protected float maxHP = 150f;
    [SerializeField] protected float currentHP;
    [SerializeField] protected float baseDamage = 15f;
    [SerializeField] protected float moveSpeed = 12f;
    [SerializeField] protected int teamId;
    [SerializeField] private float wallPerturbationDegrees = 24f;
    [SerializeField] private float ballBouncePerturbationDegrees = 18f;
    [SerializeField] private float minBounceNormalAngleDegrees = 18f;
    [SerializeField] private float hitCooldown = 0.08f;
    [SerializeField] [Range(0.05f, 1f)] private float freezeSpeedMultiplier = 0.45f;
    [SerializeField] private Vector3 initialDirection = new Vector3(1f, 0f, 0.6f);
    [SerializeField] private bool launchOnStart = true;
    [SerializeField] protected string specialAbilityName = string.Empty;
    [SerializeField] protected float specialCooldown;
    [SerializeField] protected float specialImmunityDuration;
    [SerializeField] [Range(0f, 1f)] protected float immunityDamageMultiplier = 0.5f;
    [SerializeField] protected bool debugCombatLogs;

    private static readonly List<BallBase> activeBalls = new();
    public static IReadOnlyList<BallBase> ActiveBalls => activeBalls;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetActiveBalls()
    {
        activeBalls.Clear();
        sharedIceCageMaterial = null;
    }

    public float MaxHP => maxHP;
    public float CurrentHP => currentHP;
    public float BaseDamage => baseDamage;
    public float MoveSpeed => GetEffectiveMoveSpeed();
    public int TeamId => teamId;
    public bool IsLaunched => isLaunched;
    public bool IsDefeated => isDefeated;
    public bool IsFrozen => freezeTimer > 0f;
    public bool IsRooted => rootTimer > 0f;
    public bool IsAbilityImmune => abilityImmunityTimer > 0f;
    public float AbilityImmunityRemaining => Mathf.Max(0f, abilityImmunityTimer);
    public int ImmunityDamageReductionPercent => Mathf.RoundToInt((1f - Mathf.Clamp01(immunityDamageMultiplier)) * 100f);
    public string SpecialAbilityName => string.IsNullOrEmpty(specialAbilityName) ? DefaultSpecialName : specialAbilityName;
    public float SpecialCooldown => Mathf.Max(0f, specialCooldown > 0f ? specialCooldown : DefaultSpecialCooldown);
    public float SpecialImmunityDuration => Mathf.Max(0f, specialImmunityDuration > 0f ? specialImmunityDuration : DefaultSpecialImmunityDuration);
    public float SpecialCooldownRemaining => Mathf.Max(0f, specialCooldownRemaining);
    public float SpecialCooldownNormalized => SpecialCooldown > 0.001f ? Mathf.Clamp01(specialCooldownRemaining / SpecialCooldown) : 0f;
    public virtual Color SpecialAccentColor => GetActiveBaseColor();
    public virtual string SpecialStatusNote => string.Empty;

    protected virtual string DefaultSpecialName => "Blast Wave";
    protected virtual float DefaultSpecialCooldown => 6f;
    protected virtual float DefaultSpecialImmunityDuration => 1f;

    public event Action<float, float> OnHealthChanged;
    public event Action<float, Vector3> OnDamageTaken;
    public event Action<BallBase> OnBallDefeated;
    public event Action<BallBase> OnSpecialActivated;

    protected Rigidbody rb;
    protected MeshRenderer cachedRenderer;
    private MaterialPropertyBlock propertyBlock;
    private Color originalBaseColor = Color.white;
    private readonly Dictionary<BallBase, float> lastHitTimes = new();
    private bool isLaunched;
    private bool isDefeated;
    private float freezeTimer;
    private float rootTimer;
    private float rootTickTimer;
    private float rootTickDamage;
    private float rootTickInterval;
    private BallBase rootSource;
    private float abilityImmunityTimer;
    private float specialCooldownRemaining;
    private LineRenderer immunityRing;
    private GameObject iceCageRoot;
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

    protected virtual void OnEnable()
    {
        if (!activeBalls.Contains(this))
        {
            activeBalls.Add(this);
        }
    }

    protected virtual void OnDisable()
    {
        ClearRoot(false);
        ClearAbilityImmunity();
        activeBalls.Remove(this);
    }

    protected virtual void Start()
    {
        OnHealthChanged?.Invoke(currentHP, maxHP);

        if (launchOnStart)
        {
            Launch(initialDirection);
        }
    }

    protected virtual void Update()
    {
        if (isLaunched && !isDefeated && specialCooldownRemaining > 0f)
        {
            specialCooldownRemaining = Mathf.Max(0f, specialCooldownRemaining - Time.deltaTime);
        }

        if (abilityImmunityTimer > 0f)
        {
            if (!isLaunched || isDefeated)
            {
                ClearAbilityImmunity();
            }
            else
            {
                abilityImmunityTimer = Mathf.Max(0f, abilityImmunityTimer - Time.deltaTime);
                if (abilityImmunityTimer <= 0f)
                {
                    ClearAbilityImmunity();
                }
            }
        }
    }

    protected virtual void LateUpdate()
    {
        if (abilityImmunityTimer > 0f)
        {
            UpdateImmunityRingTransform();
        }

        if (rootTimer > 0f)
        {
            UpdateIceCageTransform();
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
        specialCooldownRemaining = 0f;
        ClearRoot(false);
        ClearAbilityImmunity();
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

    public bool CanActivateSpecial()
    {
        return isLaunched && !isDefeated && specialCooldownRemaining <= 0f && CanUseSpecialEffect();
    }

    public bool TryActivateSpecial()
    {
        if (!CanActivateSpecial())
        {
            return false;
        }

        float immunityDuration = SpecialImmunityDuration;
        if (immunityDuration > 0f)
        {
            GrantAbilityImmunity(immunityDuration);
        }

        if (!ExecuteSpecial())
        {
            ClearAbilityImmunity();
            return false;
        }

        specialCooldownRemaining = SpecialCooldown;

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] activated {SpecialAbilityName} (CD {SpecialCooldown:F1}s)");
        }

        OnSpecialActivated?.Invoke(this);
        return true;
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

        if (!IsRooted && rb != null)
        {
            rb.linearVelocity = horizontal * GetEffectiveMoveSpeed();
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

        if (!IsRooted && rb != null)
        {
            rb.linearVelocity = horizontal * GetEffectiveMoveSpeed();
        }
    }

    public void ApplyExternalDirection(Vector3 direction)
    {
        if (isDefeated || !isLaunched || IsRooted || IsAbilityImmune)
        {
            return;
        }

        SetDirection(direction);
    }

    public void GrantAbilityImmunity(float duration)
    {
        if (isDefeated || duration <= 0f)
        {
            return;
        }

        abilityImmunityTimer = Mathf.Max(abilityImmunityTimer, duration);
        if (IsRooted)
        {
            ClearRoot(true);
        }

        if (IsFrozen)
        {
            ClearFreeze(true);
        }

        EnsureImmunityRing();
        if (immunityRing != null)
        {
            immunityRing.enabled = true;
            UpdateImmunityRingTransform();
        }

        RefreshVisualColor();
    }

    public void ClearAbilityImmunity()
    {
        bool wasImmune = abilityImmunityTimer > 0f;
        abilityImmunityTimer = 0f;

        if (immunityRing != null && immunityRing.enabled)
        {
            immunityRing.enabled = false;
        }

        if (wasImmune)
        {
            RefreshVisualColor();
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
        if (isDefeated || IsAbilityImmune || duration <= 0f)
        {
            return;
        }

        bool wasFrozen = IsFrozen;
        freezeTimer = Mathf.Max(freezeTimer, duration);

        if (!wasFrozen)
        {
            RefreshVisualColor();
            if (isLaunched && !IsRooted && rb != null)
            {
                Vector3 current = rb.linearVelocity;
                current.y = 0f;
                Vector3 dir = current.sqrMagnitude >= 0.0001f ? current.normalized : preFreezeDirection;
                preFreezeDirection = dir;
                rb.linearVelocity = dir * GetEffectiveMoveSpeed();
            }
        }

        if (debugCombatLogs)
        {
            Debug.Log($"[{name}] slowed for {duration:F1}s (x{freezeSpeedMultiplier:F2} speed)");
        }
    }

    public void ApplyRoot(float duration, float tickDamage = 0f, float tickInterval = 0.5f, BallBase source = null)
    {
        if (isDefeated || IsAbilityImmune || duration <= 0f)
        {
            return;
        }

        bool wasRooted = IsRooted;
        rootTimer = Mathf.Max(rootTimer, duration);
        float clampedInterval = Mathf.Max(0.1f, tickInterval);
        if (!wasRooted)
        {
            rootTickDamage = Mathf.Max(0f, tickDamage);
            rootTickInterval = clampedInterval;
            rootTickTimer = clampedInterval;
            rootSource = source;

            if (rb != null)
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
            }
        }
        else if (tickDamage > 0f)
        {
            rootTickDamage = Mathf.Max(rootTickDamage, tickDamage);
            rootTickInterval = clampedInterval;
            rootSource = source;
        }

        EnsureIceCageVisual();
        if (iceCageRoot != null)
        {
            iceCageRoot.SetActive(true);
            UpdateIceCageTransform();
        }

        RefreshVisualColor();
    }

    public void ClearRoot(bool resumeVelocity)
    {
        bool wasRooted = rootTimer > 0f;
        rootTimer = 0f;
        rootTickTimer = 0f;
        rootTickDamage = 0f;
        rootTickInterval = 0f;
        rootSource = null;

        if (iceCageRoot != null && iceCageRoot.activeSelf)
        {
            iceCageRoot.SetActive(false);
        }

        if (wasRooted && rb != null)
        {
            rb.constraints = RigidbodyConstraints.FreezePositionY;
            if (resumeVelocity && isLaunched && !isDefeated)
            {
                rb.linearVelocity = preFreezeDirection * GetEffectiveMoveSpeed();
            }
        }

        if (wasRooted)
        {
            RefreshVisualColor();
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

        if (IsAbilityImmune)
        {
            amount *= Mathf.Clamp01(immunityDamageMultiplier);
            if (amount <= 0f)
            {
                return 0f;
            }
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
            ClearRoot(false);
            ClearAbilityImmunity();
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

    public static float GetHorizontalRadius(BallBase ball)
    {
        return ball != null ? Mathf.Max(0.25f, ball.transform.lossyScale.x * 0.5f) : 0.5f;
    }

    protected virtual bool CanUseSpecialEffect()
    {
        return true;
    }

    protected virtual bool ExecuteSpecial()
    {
        DealRadialBlast(transform.position, 5.2f, 12f, SpecialAccentColor, 1f, 0f, true, false, out _);
        return true;
    }

    protected int DealRadialBlast(
        Vector3 origin,
        float radius,
        float damage,
        Color ringColor,
        float radialPushSign,
        float freezeSeconds,
        bool triggerOnTakeHit,
        bool notifyExternalHit,
        out float totalDamageDealt)
    {
        ShockwaveEffect.Spawn(origin, 0.45f, radius, 0.36f, ringColor, 0.30f);

        totalDamageDealt = 0f;
        int hitCount = 0;
        for (int i = activeBalls.Count - 1; i >= 0; i--)
        {
            if (i >= activeBalls.Count)
            {
                continue;
            }

            BallBase enemy = activeBalls[i];
            if (enemy == null || enemy == this || enemy.isDefeated || enemy.teamId == teamId || !enemy.gameObject.activeInHierarchy)
            {
                continue;
            }

            Vector3 delta = enemy.transform.position - origin;
            delta.y = 0f;
            float reach = radius + GetHorizontalRadius(enemy);
            if (delta.sqrMagnitude > reach * reach)
            {
                continue;
            }

            hitCount++;
            if (Mathf.Abs(radialPushSign) > 0.01f)
            {
                Vector3 pushDir = delta.sqrMagnitude >= 0.0001f ? delta.normalized : Vector3.forward;
                enemy.ApplyExternalDirection(pushDir * Mathf.Sign(radialPushSign));
            }

            if (freezeSeconds > 0f)
            {
                enemy.ApplyFreeze(freezeSeconds);
            }

            float dealt = enemy.TakeDamage(damage, enemy.transform.position + Vector3.up * 0.25f, this, triggerOnTakeHit);
            totalDamageDealt += dealt;

            if (notifyExternalHit && dealt > 0f && !isDefeated)
            {
                OnHitEnemy(enemy, dealt);
            }
        }

        return hitCount;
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

    private float GetEffectiveMoveSpeed()
    {
        float speed = GetCurrentMoveSpeed();
        return IsFrozen ? speed * Mathf.Clamp(freezeSpeedMultiplier, 0.05f, 1f) : speed;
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
        if (IsAbilityImmune)
        {
            ApplyColorTint(Color.Lerp(GetActiveBaseColor(), ImmunityTintColor, 0.45f));
        }
        else if (IsRooted)
        {
            ApplyColorTint(Color.Lerp(GetActiveBaseColor(), RootedTintColor, 0.78f));
        }
        else if (IsFrozen)
        {
            ApplyColorTint(Color.Lerp(GetActiveBaseColor(), FrozenTintColor, 0.65f));
        }
        else
        {
            ApplyColorTint(GetActiveBaseColor());
        }
    }

    protected BallBase FindNearestEnemy()
    {
        BallBase nearest = null;
        float bestSqr = float.MaxValue;
        Vector3 selfPos = transform.position;

        for (int i = 0; i < activeBalls.Count; i++)
        {
            BallBase candidate = activeBalls[i];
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
            if (freezeTimer <= 0f)
            {
                ClearFreeze(false);
            }
        }

        if (rootTimer > 0f)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rootTimer -= Time.fixedDeltaTime;

            if (rootTickDamage > 0f && rootTickInterval > 0f)
            {
                rootTickTimer -= Time.fixedDeltaTime;
                while (rootTickTimer <= 0.001f && !isDefeated && !IsAbilityImmune)
                {
                    rootTickTimer += rootTickInterval;
                    TakeDamage(rootTickDamage, transform.position + Vector3.up * 0.25f, rootSource, false);
                }
            }

            if (!isDefeated && rootTimer <= 0f)
            {
                ClearRoot(true);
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
        rb.linearVelocity = dir * GetEffectiveMoveSpeed();
    }

    protected virtual void OnCollisionEnter(Collision col)
    {
        if (!isLaunched || isDefeated)
        {
            return;
        }

        if (col.gameObject.CompareTag("Wall"))
        {
            if (!IsRooted)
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

        if (rb != null && !IsRooted)
        {
            rb.constraints = RigidbodyConstraints.FreezePositionY;
            if (resumeVelocity && wasFrozen && isLaunched && !isDefeated)
            {
                Vector3 current = rb.linearVelocity;
                current.y = 0f;
                Vector3 dir = current.sqrMagnitude >= 0.0001f ? current.normalized : preFreezeDirection;
                preFreezeDirection = dir;
                rb.linearVelocity = dir * GetEffectiveMoveSpeed();
            }
        }

        RefreshVisualColor();
    }

    private void EnsureImmunityRing()
    {
        Material mat = ShockwaveEffect.SharedRingMaterial;
        if (immunityRing != null)
        {
            if (immunityRing.sharedMaterial != mat)
            {
                immunityRing.sharedMaterial = mat;
            }
            return;
        }

        GameObject ringObj = new GameObject("AbilityImmunityRing");
        ringObj.transform.SetParent(transform, false);
        immunityRing = ringObj.AddComponent<LineRenderer>();
        immunityRing.useWorldSpace = false;
        immunityRing.loop = true;
        Vector3[] unitCircle = ShockwaveEffect.SharedUnitCircle;
        immunityRing.positionCount = unitCircle.Length;
        immunityRing.SetPositions(unitCircle);
        immunityRing.startWidth = 0.14f;
        immunityRing.endWidth = 0.14f;
        immunityRing.numCornerVertices = 2;
        immunityRing.alignment = LineAlignment.TransformZ;
        immunityRing.shadowCastingMode = ShadowCastingMode.Off;
        immunityRing.receiveShadows = false;
        immunityRing.reflectionProbeUsage = ReflectionProbeUsage.Off;
        immunityRing.sharedMaterial = mat;
        immunityRing.startColor = ImmunityRingColor;
        immunityRing.endColor = ImmunityRingColor;
        if (mat != null && (mat.shader == null || mat.shader.name != "Sprites/Default"))
        {
            MaterialPropertyBlock ringBlock = new MaterialPropertyBlock();
            if (mat.HasProperty(BaseColorId))
            {
                ringBlock.SetColor(BaseColorId, ImmunityRingColor);
            }
            if (mat.HasProperty(ColorId))
            {
                ringBlock.SetColor(ColorId, ImmunityRingColor);
            }
            immunityRing.SetPropertyBlock(ringBlock);
        }
        immunityRing.enabled = false;
    }

    private void UpdateImmunityRingTransform()
    {
        if (immunityRing == null)
        {
            return;
        }

        Transform ringTransform = immunityRing.transform;
        Vector3 pos = transform.position;
        ringTransform.SetPositionAndRotation(new Vector3(pos.x, ImmunityRingY, pos.z), FlatRingRotation);
        float scale = ImmunityRingBaseScale + ImmunityRingPulseAmplitude * Mathf.Sin(Time.time * ImmunityRingPulseSpeed);
        ringTransform.localScale = new Vector3(scale, scale, 1f);
    }

    private void EnsureIceCageVisual()
    {
        if (iceCageRoot != null)
        {
            return;
        }

        iceCageRoot = new GameObject("IceCageVisual");
        iceCageRoot.transform.SetParent(transform, false);
        Mesh barMesh = BallProjectile.SharedCubeMesh;
        Material barMat = GetSharedIceCageMaterial();
        Vector3 barScale = new Vector3(0.11f, IceCageBarHeight, 0.11f);
        float barCenterY = IceCageBarHeight * 0.5f;

        for (int i = 0; i < IceCageSides; i++)
        {
            Vector3 p = IceCageHexPoints[i];
            GameObject bar = new GameObject($"IceBar_{i}");
            bar.transform.SetParent(iceCageRoot.transform, false);
            bar.transform.localPosition = new Vector3(p.x, barCenterY, p.y);
            bar.transform.localRotation = Quaternion.Euler(0f, -i * (360f / IceCageSides), 0f);
            bar.transform.localScale = barScale;
            MeshFilter mf = bar.AddComponent<MeshFilter>();
            mf.sharedMesh = barMesh;
            MeshRenderer mr = bar.AddComponent<MeshRenderer>();
            mr.sharedMaterial = barMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        CreateCageRim("BottomRim", iceCageRoot.transform, 0.18f);
        CreateCageRim("TopRim", iceCageRoot.transform, IceCageBarHeight - 0.08f);
        iceCageRoot.SetActive(false);
    }

    private static void CreateCageRim(string rimName, Transform parent, float localY)
    {
        GameObject rimObj = new GameObject(rimName);
        rimObj.transform.SetParent(parent, false);
        rimObj.transform.localPosition = new Vector3(0f, localY, 0f);
        rimObj.transform.localRotation = FlatRingRotation;
        LineRenderer lr = rimObj.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = IceCageHexPoints.Length;
        lr.SetPositions(IceCageHexPoints);
        lr.startWidth = 0.09f;
        lr.endWidth = 0.09f;
        lr.alignment = LineAlignment.TransformZ;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        lr.sharedMaterial = ShockwaveEffect.SharedRingMaterial;
        lr.startColor = IceCageRimColor;
        lr.endColor = IceCageRimColor;
    }

    private void UpdateIceCageTransform()
    {
        if (iceCageRoot == null)
        {
            return;
        }

        Vector3 pos = transform.position;
        iceCageRoot.transform.SetPositionAndRotation(new Vector3(pos.x, 0f, pos.z), Quaternion.identity);
    }

    private static Material GetSharedIceCageMaterial()
    {
        if (sharedIceCageMaterial != null)
        {
            return sharedIceCageMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Sprites/Default")
            ?? Shader.Find("Unlit/Color");
        sharedIceCageMaterial = new Material(shader);
        sharedIceCageMaterial.enableInstancing = true;
        if (sharedIceCageMaterial.HasProperty(BaseColorId))
        {
            sharedIceCageMaterial.SetColor(BaseColorId, IceCageBarColor);
        }
        if (sharedIceCageMaterial.HasProperty(ColorId))
        {
            sharedIceCageMaterial.SetColor(ColorId, IceCageBarColor);
        }
        return sharedIceCageMaterial;
    }

    private static Vector3[] BuildHexRing(int sides, float radius)
    {
        Vector3[] points = new Vector3[sides];
        float step = (Mathf.PI * 2f) / sides;
        for (int i = 0; i < sides; i++)
        {
            float angle = i * step;
            points[i] = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
        }
        return points;
    }

    private void HandleBallCollision(BallBase enemy, Collision col)
    {
        if (enemy == null || enemy == this || enemy.isDefeated || enemy.teamId == teamId)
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

        if (!isDefeated && !IsRooted && !IsAbilityImmune && ballBouncePerturbationDegrees > 0f)
        {
            Vector3 normal = col.contactCount > 0
                ? col.GetContact(0).normal
                : transform.position - enemy.transform.position;
            ApplyPerturbedBounce(rb.linearVelocity, normal, ballBouncePerturbationDegrees);
        }
    }

    private void HandleWallBounce(Collision col)
    {
        Vector3 horizontal = rb.linearVelocity;
        horizontal.y = 0f;
        if (horizontal.sqrMagnitude < 0.0001f)
        {
            horizontal = preFreezeDirection;
        }

        if (col.contactCount > 0)
        {
            Vector3 normal = col.GetContact(0).normal;
            normal.y = 0f;
            if (normal.sqrMagnitude > 0.0001f)
            {
                ApplyPerturbedBounce(horizontal, normal, wallPerturbationDegrees);
                return;
            }
        }

        float offset = UnityEngine.Random.Range(-wallPerturbationDegrees, wallPerturbationDegrees);
        Vector3 fallback = Quaternion.AngleAxis(offset, Vector3.up) * NormalizeHorizontal(horizontal);
        preFreezeDirection = fallback.normalized;
        rb.linearVelocity = preFreezeDirection * GetEffectiveMoveSpeed();
    }

    private void ApplyPerturbedBounce(Vector3 incoming, Vector3 contactNormal, float maxOffsetDegrees)
    {
        Vector3 normal = NormalizeHorizontal(contactNormal);
        Vector3 dir = NormalizeHorizontal(incoming);
        if (Vector3.Dot(dir, normal) < 0f)
        {
            dir = Vector3.Reflect(dir, normal);
        }

        float offset = UnityEngine.Random.Range(-maxOffsetDegrees, maxOffsetDegrees);
        Vector3 perturbed = Quaternion.AngleAxis(offset, Vector3.up) * dir;

        float maxAngleFromNormal = Mathf.Clamp(90f - minBounceNormalAngleDegrees, 5f, 89f);
        float signedAngle = Vector3.SignedAngle(normal, perturbed, Vector3.up);
        float clampedAngle = Mathf.Clamp(signedAngle, -maxAngleFromNormal, maxAngleFromNormal);
        Vector3 finalDir = Quaternion.AngleAxis(clampedAngle, Vector3.up) * normal;

        preFreezeDirection = finalDir.normalized;
        rb.linearVelocity = preFreezeDirection * GetEffectiveMoveSpeed();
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
