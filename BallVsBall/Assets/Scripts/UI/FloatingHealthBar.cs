using UnityEngine;
using UnityEngine.UI;

public class FloatingHealthBar : MonoBehaviour
{
    [SerializeField] private Image fillImage;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 1.35f, 0f);
    [SerializeField] private Color highHealthColor = new Color(0.22f, 0.85f, 0.42f, 1f);
    [SerializeField] private Color midHealthColor = new Color(0.96f, 0.76f, 0.18f, 1f);
    [SerializeField] private Color lowHealthColor = new Color(0.92f, 0.25f, 0.22f, 1f);

    private BallBase targetBall;
    private Transform cachedCameraTransform;

    public void Bind(BallBase ball)
    {
        Unbind();
        targetBall = ball;

        if (targetBall == null)
        {
            gameObject.SetActive(false);
            return;
        }

        targetBall.OnHealthChanged += HandleHealthChanged;
        targetBall.OnBallDefeated += HandleBallDefeated;
        HandleHealthChanged(targetBall.CurrentHP, targetBall.MaxHP);
        UpdateTransform();
        gameObject.SetActive(targetBall.gameObject.activeInHierarchy);
    }

    private void LateUpdate()
    {
        if (targetBall == null)
        {
            Destroy(gameObject);
            return;
        }

        if (!targetBall.gameObject.activeInHierarchy || targetBall.IsDefeated)
        {
            gameObject.SetActive(false);
            return;
        }

        UpdateTransform();
    }

    private void OnDestroy()
    {
        Unbind();
    }

    private void UpdateTransform()
    {
        transform.position = targetBall.transform.position + worldOffset;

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

    private void HandleHealthChanged(float current, float max)
    {
        if (fillImage == null)
        {
            return;
        }

        float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        fillImage.fillAmount = ratio;
        fillImage.color = ratio > 0.5f
            ? Color.Lerp(midHealthColor, highHealthColor, (ratio - 0.5f) * 2f)
            : Color.Lerp(lowHealthColor, midHealthColor, ratio * 2f);
    }

    private void HandleBallDefeated(BallBase ball)
    {
        gameObject.SetActive(false);
    }

    private void Unbind()
    {
        if (targetBall != null)
        {
            targetBall.OnHealthChanged -= HandleHealthChanged;
            targetBall.OnBallDefeated -= HandleBallDefeated;
            targetBall = null;
        }
    }
}
