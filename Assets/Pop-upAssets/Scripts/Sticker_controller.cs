
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class StickerOverlayController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image overlaySticker;
    [SerializeField] private CanvasGroup background;
    [SerializeField] private CanvasGroup controls;
    [SerializeField] private RectTransform redButton;
    [SerializeField] private RectTransform greenButton;

    [Header("Glow References")]
    [SerializeField] private GameObject rainbowGlow;
    [SerializeField] private GameObject whiteGlow;
    [SerializeField] private CanvasGroup whiteGlowCanvasGroup;
    [SerializeField] private GameObject finalGlow;

    [Header("White Glow Animation")]
    [SerializeField] private float whiteGlowTargetAlpha = 1f;
    [SerializeField] private Ease whiteGlowEase = Ease.OutCubic;

    [Header("VFX References")]
    [SerializeField] private Behaviour[] starComponents;
    [SerializeField] private ParticleSystem fireflyPoof;
    [SerializeField] private GameObject shineDownImage;
    [SerializeField] private RectTransform crownContainer;
    [SerializeField] private GameObject sparkleVFX;
    [SerializeField] private GameObject circleVFX;
    [SerializeField] private GameObject starShineVFX;

    [Header("Card Animation")]
    [SerializeField] private float duration = 0.45f;
    [SerializeField] private Ease moveEase = Ease.OutCubic;
    [SerializeField] private Ease scaleEase = Ease.OutBack;
    [SerializeField] private float startRotation = 12f;

    [Header("Button Animation")]
    [SerializeField] private float buttonDelay = 0.25f;
    [SerializeField] private float buttonDuration = 0.25f;
    [SerializeField] private float buttonOvershoot = 1.08f;
    [SerializeField] private float buttonStartScale = 0.8f;

    [Header("Green Button - Spin Animation")]
    [SerializeField] private int totalSpins = 12;
    [SerializeField] private float initialSpinDuration = 0.65f;
    [SerializeField] private float minimumSpinDuration = 0.12f;
    [SerializeField] private float spinAcceleration = 0.85f;
    [SerializeField] private float minimumScale = 0.5f;
    [SerializeField] private float enlargedScale = 1.25f;

    [Header("Return Animation")]
    [SerializeField] private float returnDuration = 2f;
    [SerializeField] private float returnSpins = 3f;
    [SerializeField] private Ease returnEase = Ease.InOutCubic;

    private enum StickerState
    {
        Closed,
        Opening,
        Preview,
        ConfirmSpinning,
        WaitingForReturn,
        SpinningReturn
    }

    private StickerState state = StickerState.Closed;

    private RectTransform stickerRect;
    private Image selectedSticker;

    private Vector3 finalPosition;
    private Vector3 finalScale;
    private Quaternion finalRotation;

    private Vector3 redFinalScale;
    private Vector3 greenFinalScale;

    private Vector3 originalPosition;
    private Vector3 originalScale;

    private Sequence sequence;

    private Material spinShineMaterial;

    private static readonly int ShineAmountID =
        Shader.PropertyToID("_ShineAmount");

    private void Awake()
    {
        stickerRect = overlaySticker.rectTransform;

        finalPosition = stickerRect.position;
        finalScale = stickerRect.localScale;
        finalRotation = stickerRect.localRotation;

        redFinalScale = redButton.localScale;
        greenFinalScale = greenButton.localScale;

        InitializeSpinMaterial();

        SetSpinShine(false);
        SetStarsEnabled(false);
        ResetPostSpinVFX();
        ResetGlows();
    }

    // ========================================
    // GLOW MANAGEMENT
    // ========================================

    private void ResetGlows()
    {
        if (rainbowGlow != null)
            rainbowGlow.SetActive(false);

        if (whiteGlowCanvasGroup != null)
        {
            whiteGlowCanvasGroup.DOKill();
            whiteGlowCanvasGroup.alpha = 0f;
        }

        if (whiteGlow != null)
            whiteGlow.SetActive(false);

        if (finalGlow != null)
            finalGlow.SetActive(false);
    }

    private void StartOverlayRainbow()
    {
        ResetGlows();

        if (rainbowGlow != null)
            rainbowGlow.SetActive(true);
    }

    private void StartWhiteGlow()
    {
        if (whiteGlow == null || whiteGlowCanvasGroup == null)
            return;

        whiteGlowCanvasGroup.DOKill();

        whiteGlow.SetActive(true);
        whiteGlowCanvasGroup.alpha = 0f;
    }

    private void StopWhiteGlow()
    {
        if (whiteGlowCanvasGroup != null)
        {
            whiteGlowCanvasGroup.DOKill();
            whiteGlowCanvasGroup.alpha = 0f;
        }

        if (whiteGlow != null)
            whiteGlow.SetActive(false);
    }

    private void StartFinalGlow()
    {
        StopWhiteGlow();

        if (finalGlow != null)
            finalGlow.SetActive(true);
    }

    private void StopAllGlows()
    {
        ResetGlows();
    }

    // ========================================
    // MATERIAL INITIALIZATION
    // ========================================

    private void InitializeSpinMaterial()
    {
        if (overlaySticker.material == null ||
            !overlaySticker.material.HasProperty(ShineAmountID))
        {
            Debug.LogWarning(
                "Assign the StickerSpinShine material " +
                "to the Overlay Sticker Image.",
                this
            );

            return;
        }

        spinShineMaterial =
            new Material(overlaySticker.material);

        spinShineMaterial.SetFloat(
            ShineAmountID,
            0f
        );

        overlaySticker.material = spinShineMaterial;

        ApplyCrownMaterial();
    }

    // ========================================
    // CROWN MATERIAL
    // ========================================

    private void ApplyCrownMaterial()
    {
        if (crownContainer == null ||
            spinShineMaterial == null)
            return;

        Image[] crowns =
            crownContainer.GetComponentsInChildren<Image>(true);

        foreach (Image crown in crowns)
        {
            if (crown.transform == crownContainer)
                continue;

            if (!crown.material.HasProperty(ShineAmountID))
                continue;

            crown.material = spinShineMaterial;
        }
    }

    // ========================================
    // OPEN OVERLAY
    // ========================================

    public void Open(Image newSelectedSticker)
    {
        if (newSelectedSticker == null)
            return;

        sequence?.Kill();

        if (!gameObject.activeSelf)
            gameObject.SetActive(true);

        selectedSticker = newSelectedSticker;
        state = StickerState.Opening;

        ApplyCrownMaterial();

        SetSpinShine(false);
        ResetPostSpinVFX();
        SetStarsEnabled(true);

        // Rainbow glow is active throughout the preview.
        StartOverlayRainbow();

        overlaySticker.sprite = selectedSticker.sprite;
        overlaySticker.color = selectedSticker.color;
        overlaySticker.preserveAspect = true;
        overlaySticker.enabled = true;

        stickerRect.position = finalPosition;
        stickerRect.localScale = finalScale;
        stickerRect.localRotation = finalRotation;

        Vector3[] sourceCorners = new Vector3[4];
        Vector3[] targetCorners = new Vector3[4];

        selectedSticker.rectTransform.GetWorldCorners(sourceCorners);
        stickerRect.GetWorldCorners(targetCorners);

        float sourceWidth = Vector3.Distance(
            sourceCorners[0], sourceCorners[3]);

        float targetWidth = Vector3.Distance(
            targetCorners[0], targetCorners[3]);

        float scaleRatio = targetWidth > 0f
            ? sourceWidth / targetWidth
            : 1f;

        originalPosition =
            selectedSticker.rectTransform.position;

        originalScale = finalScale * scaleRatio;

        stickerRect.position = originalPosition;
        stickerRect.localScale = originalScale;

        stickerRect.localRotation =
            Quaternion.Euler(0f, 0f, startRotation);

        background.alpha = 0f;
        controls.alpha = 1f;
        controls.gameObject.SetActive(false);

        redButton.localScale =
            redFinalScale * buttonStartScale;

        greenButton.localScale =
            greenFinalScale * buttonStartScale;

        controls.interactable = false;
        controls.blocksRaycasts = false;

        sequence = DOTween.Sequence();

        sequence.Join(
            stickerRect.DOMove(finalPosition, duration)
                .SetEase(moveEase)
        );

        sequence.Join(
            stickerRect.DOScale(finalScale, duration)
                .SetEase(scaleEase)
        );

        sequence.Join(
            stickerRect.DOLocalRotateQuaternion(
                finalRotation, duration
            ).SetEase(Ease.OutCubic)
        );

        sequence.Join(
            background.DOFade(1f, 0.25f)
        );

        sequence.InsertCallback(buttonDelay, () =>
        {
            controls.gameObject.SetActive(true);
        });

        sequence.Insert(
            buttonDelay,
            redButton.DOScale(
                redFinalScale * buttonOvershoot,
                buttonDuration * 0.6f
            ).SetEase(Ease.OutCubic)
        );

        sequence.Insert(
            buttonDelay + buttonDuration * 0.6f,
            redButton.DOScale(
                redFinalScale,
                buttonDuration * 0.4f
            ).SetEase(Ease.OutCubic)
        );

        sequence.Insert(
            buttonDelay,
            greenButton.DOScale(
                greenFinalScale * buttonOvershoot,
                buttonDuration * 0.6f
            ).SetEase(Ease.OutCubic)
        );

        sequence.Insert(
            buttonDelay + buttonDuration * 0.6f,
            greenButton.DOScale(
                greenFinalScale,
                buttonDuration * 0.4f
            ).SetEase(Ease.OutCubic)
        );

        sequence.OnComplete(() =>
        {
            state = StickerState.Preview;

            controls.interactable = true;
            controls.blocksRaycasts = true;
        });
    }

    // ========================================
    // GREEN BUTTON - CONFIRM SPIN
    // ========================================

    public void GreenButtonClicked()
    {
        if (state != StickerState.Preview)
            return;

        sequence?.Kill();

        state = StickerState.ConfirmSpinning;

        // Remove the initial rainbow glow when spinning starts.
        if (rainbowGlow != null)
            rainbowGlow.SetActive(false);

        StopWhiteGlow();

        if (finalGlow != null)
            finalGlow.SetActive(false);

        SetStarsEnabled(false);
        ResetPostSpinVFX();

        controls.interactable = false;
        controls.blocksRaycasts = false;
        controls.gameObject.SetActive(false);

        stickerRect.position = finalPosition;
        stickerRect.localScale = finalScale;
        stickerRect.localRotation = finalRotation;

        ApplyCrownMaterial();

        SetSpinShine(true);

        sequence = DOTween.Sequence();

        float currentTime = 0f;

        float currentSpinDuration =
            Mathf.Max(0.01f, initialSpinDuration);

        int spins = Mathf.Max(12, totalSpins);

        for (int i = 1; i <= spins; i++)
        {
            float targetScale = 1f;

            if (i >= 9 && i <= 11)
            {
                float progress = (i - 8f) / 3f;

                targetScale = Mathf.Lerp(
                    1f,
                    minimumScale,
                    progress
                );
            }
            else if (i >= 12)
            {
                targetScale = enlargedScale;
            }

            // ====================================
            // WHITE GLOW: START AFTER SPIN 3
            // ====================================

            if (i == 4)
            {
                float whiteGlowDuration = 0f;

                // Calculate the combined duration of spins 4-11.
                float durationToSimulate = currentSpinDuration;

                for (int j = 4; j <= 11; j++)
                {
                    whiteGlowDuration += durationToSimulate;

                    durationToSimulate = Mathf.Max(
                        minimumSpinDuration,
                        durationToSimulate * spinAcceleration
                    );
                }

                sequence.InsertCallback(currentTime, () =>
                {
                    StartWhiteGlow();
                });

                if (whiteGlowCanvasGroup != null)
                {
                    sequence.Insert(
                        currentTime,
                        whiteGlowCanvasGroup.DOFade(
                            whiteGlowTargetAlpha,
                            whiteGlowDuration
                        ).SetEase(whiteGlowEase)
                    );
                }
            }

            // ====================================
            // FINAL GLOW: START AT SPIN 12
            // ====================================

            if (i == 12)
            {
                sequence.InsertCallback(currentTime, () =>
                {
                    StartFinalGlow();
                });
            }

            float halfDuration =
                currentSpinDuration * 0.5f;

            sequence.Insert(
                currentTime,
                stickerRect.DOScaleX(
                    finalScale.x * targetScale * 0.01f,
                    halfDuration
                ).SetEase(Ease.InCubic)
            );

            sequence.Insert(
                currentTime + halfDuration,
                stickerRect.DOScaleX(
                    finalScale.x * targetScale,
                    halfDuration
                ).SetEase(Ease.OutCubic)
            );

            sequence.Insert(
                currentTime,
                stickerRect.DOScaleY(
                    finalScale.y * targetScale,
                    currentSpinDuration
                ).SetEase(Ease.InOutSine)
            );

            currentTime += currentSpinDuration;

            currentSpinDuration = Mathf.Max(
                minimumSpinDuration,
                currentSpinDuration * spinAcceleration
            );
        }

        sequence.OnComplete(() =>
        {
            stickerRect.localScale =
                finalScale * enlargedScale;

            SetSpinShine(false);

            // Final glow stays active.
            StopWhiteGlow();

            state = StickerState.WaitingForReturn;

            SetStarsEnabled(true);
            PlayPostSpinVFX();
        });
    }

    // ========================================
    // BACKGROUND CLICK
    // ========================================

    public void BackgroundClicked()
    {
        switch (state)
        {
            case StickerState.Preview:

                gameObject.SetActive(false);
                break;

            case StickerState.WaitingForReturn:

                StartSpinningReturn();
                break;

            default:
                break;
        }
    }

    // ========================================
    // SLOW SPINNING RETURN
    // ========================================

    private void StartSpinningReturn()
    {
        if (selectedSticker == null)
            return;

        sequence?.Kill();

        state = StickerState.SpinningReturn;

        // Keep the final glow active during the return.
        // Other VFX are disabled as before.
        SetSpinShine(false);
        SetStarsEnabled(false);
        ResetPostSpinVFX();

        Vector3 startPosition = stickerRect.position;
        Vector3 startScale = stickerRect.localScale;

        Vector3 targetPosition =
            selectedSticker.rectTransform.position;

        Vector3 targetScale = originalScale;

        int spins = Mathf.Max(
            1,
            Mathf.RoundToInt(returnSpins)
        );

        float elapsed = 0f;

        sequence = DOTween.Sequence();

        sequence.Append(
            DOTween.To(
                () => elapsed,
                value =>
                {
                    elapsed = value;

                    float movementProgress =
                        DOVirtual.EasedValue(
                            0f,
                            1f,
                            value,
                            returnEase
                        );

                    stickerRect.position =
                        Vector3.LerpUnclamped(
                            startPosition,
                            targetPosition,
                            movementProgress
                        );

                    Vector3 currentScale =
                        Vector3.LerpUnclamped(
                            startScale,
                            targetScale,
                            movementProgress
                        );

                    float spinProgress = value * spins;

                    float flipWidth = Mathf.Abs(
                        Mathf.Cos(
                            spinProgress * Mathf.PI * 2f
                        )
                    );

                    flipWidth = Mathf.Max(
                        0.01f,
                        flipWidth
                    );

                    currentScale.x *= flipWidth;

                    stickerRect.localScale = currentScale;
                },
                1f,
                returnDuration
            ).SetEase(Ease.Linear)
        );

        sequence.OnComplete(() =>
        {
            stickerRect.position = targetPosition;
            stickerRect.localScale = targetScale;
            stickerRect.localRotation = finalRotation;

            // Final glow disappears when return finishes.
            StopAllGlows();

            state = StickerState.Closed;

            gameObject.SetActive(false);
        });
    }

    // ========================================
    // WHITE SPIN SHADER
    // ========================================

    private void SetSpinShine(bool isEnabled)
    {
        if (spinShineMaterial == null)
            return;

        float shineAmount = isEnabled ? 1f : 0f;

        spinShineMaterial.SetFloat(
            ShineAmountID,
            shineAmount
        );

        UpdateRenderedShine(
            overlaySticker,
            shineAmount
        );

        if (crownContainer == null)
            return;

        Image[] crowns =
            crownContainer.GetComponentsInChildren<Image>(true);

        foreach (Image crown in crowns)
        {
            if (crown.transform == crownContainer)
                continue;

            if (crown.material != spinShineMaterial)
                continue;

            UpdateRenderedShine(
                crown,
                shineAmount
            );
        }
    }

    private void UpdateRenderedShine(
        Image image,
        float shineAmount)
    {
        if (image == null)
            return;

        Material renderedMaterial =
            image.materialForRendering;

        if (renderedMaterial != null &&
            renderedMaterial.HasProperty(ShineAmountID))
        {
            renderedMaterial.SetFloat(
                ShineAmountID,
                shineAmount
            );
        }
    }

    // ========================================
    // REGULAR STAR VFX
    // ========================================

    private void SetStarsEnabled(bool isEnabled)
    {
        if (starComponents == null)
            return;

        foreach (Behaviour stars in starComponents)
        {
            if (stars != null)
                stars.enabled = isEnabled;
        }
    }

    // ========================================
    // POST-SPIN VFX
    // ========================================

    private void PlayPostSpinVFX()
    {
        if (fireflyPoof != null)
        {
            fireflyPoof.gameObject.SetActive(true);

            fireflyPoof.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            fireflyPoof.Play(true);
        }

        if (shineDownImage != null)
            shineDownImage.SetActive(true);

        if (sparkleVFX != null)
            sparkleVFX.SetActive(true);

        if (circleVFX != null)
            circleVFX.SetActive(true);

        if (starShineVFX != null)
            starShineVFX.SetActive(true);
    }

    private void ResetPostSpinVFX()
    {
        if (fireflyPoof != null)
        {
            fireflyPoof.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            fireflyPoof.gameObject.SetActive(false);
        }

        if (shineDownImage != null)
            shineDownImage.SetActive(false);

        if (sparkleVFX != null)
            sparkleVFX.SetActive(false);

        if (circleVFX != null)
            circleVFX.SetActive(false);

        if (starShineVFX != null)
            starShineVFX.SetActive(false);
    }

    // ========================================
    // OVERLAY CLEANUP
    // ========================================

    private void OnDisable()
    {
        sequence?.Kill();
        sequence = null;

        state = StickerState.Closed;

        SetSpinShine(false);
        SetStarsEnabled(false);
        ResetPostSpinVFX();
        StopAllGlows();

        if (stickerRect != null)
        {
            stickerRect.position = finalPosition;
            stickerRect.localScale = finalScale;
            stickerRect.localRotation = finalRotation;
        }

        if (redButton != null)
            redButton.localScale = redFinalScale;

        if (greenButton != null)
            greenButton.localScale = greenFinalScale;

        if (controls != null)
        {
            controls.gameObject.SetActive(true);
            controls.alpha = 1f;
            controls.interactable = false;
            controls.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        sequence?.Kill();

        if (whiteGlowCanvasGroup != null)
            whiteGlowCanvasGroup.DOKill();

        if (spinShineMaterial != null)
            Destroy(spinShineMaterial);
    }
}
