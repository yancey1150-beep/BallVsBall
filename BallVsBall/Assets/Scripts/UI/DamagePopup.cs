using System;
using UnityEngine;
using UnityEngine.UI;

public class DamagePopup : MonoBehaviour
{
    [SerializeField] private Text valueText;
    [SerializeField] private float floatSpeed = 2.1f;
    [SerializeField] private float lifetime = 0.75f;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color heavyHitColor = new Color(1f, 0.82f, 0.25f, 1f);
    [SerializeField] private float heavyHitThreshold = 19f;

    private float elapsed;
    private Color baseColor;
    private Transform cachedCameraTransform;
    private Action<DamagePopup> releaseCallback;

    public void Initialize(float damageAmount, Action<DamagePopup> onRelease = null)
    {
        elapsed = 0f;
        releaseCallback = onRelease;
        baseColor = damageAmount >= heavyHitThreshold ? heavyHitColor : normalColor;

        if (valueText != null)
        {
            valueText.text = Mathf.Approximately(damageAmount, Mathf.Round(damageAmount))
                ? $"-{Mathf.RoundToInt(damageAmount)}"
                : $"-{damageAmount:F1}";
            valueText.color = baseColor;
        }

        FaceCamera();
    }

    private void LateUpdate()
    {
        elapsed += Time.deltaTime;
        transform.position += Vector3.up * (floatSpeed * Time.deltaTime);
        FaceCamera();

        if (valueText != null)
        {
            float alpha = lifetime > 0f ? 1f - Mathf.Clamp01(elapsed / lifetime) : 0f;
            valueText.color = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
        }

        if (elapsed >= lifetime)
        {
            if (releaseCallback != null)
            {
                releaseCallback(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }

    private void FaceCamera()
    {
        if (cachedCameraTransform == null || !cachedCameraTransform.gameObject.activeInHierarchy)
        {
            Camera cam = Camera.main;
            cachedCameraTransform = cam != null ? cam.transform : null;
        }

        if (cachedCameraTransform != null)
        {
            transform.rotation = cachedCameraTransform.rotation;
        }
    }
}
