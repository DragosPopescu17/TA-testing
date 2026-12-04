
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

    // Shared runtime material for the sticker and crowns.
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

        // Reset all effects.
        SetSpinShine(false);
        SetStarsEnabled(false);
        ResetPostSpinVFX();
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

        // Create a separate runtime material.
        spinShineMaterial =
            new Material(overlaySticker.material);

        spinShineMaterial.SetFloat(
            ShineAmountID,
            0f
        );

        overlaySticker.material = spinShineMaterial;

        // Apply the same material to the crowns.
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
            // Ignore the container itself.
            if (crown.transform == crownContainer)
                continue;

            // Only affect Images using the shine shader.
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

        // Refresh crown material references.
        ApplyCrownMaterial();

        // Reset VFX for the new sticker.
        SetSpinShine(false);
        ResetPostSpinVFX();
        SetStarsEnabled(true);

        // Copy selected sticker appearance.
        overlaySticker.sprite = selectedSticker.sprite;
        overlaySticker.color = selectedSticker.color;
        overlaySticker.preserveAspect = true;
        overlaySticker.enabled = true;

        // Reset card before calculating dimensions.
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

        // Starting sticker state.
        stickerRect.position = originalPosition;
        stickerRect.localScale = originalScale;

        stickerRect.localRotation =
            Quaternion.Euler(0f, 0f, startRotation);

        // Background fades, buttons do not.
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

        // Move to center.
        sequence.Join(
            stickerRect.DOMove(finalPosition, duration)
                .SetEase(moveEase)
        );

        // Scale to preview size.
        sequence.Join(
            stickerRect.DOScale(finalScale, duration)
                .SetEase(scaleEase)
        );

        // Straighten the sticker.
        sequence.Join(
            stickerRect.DOLocalRotateQuaternion(
                finalRotation, duration
            ).SetEase(Ease.OutCubic)
        );

        // Background fade.
        sequence.Join(
            background.DOFade(1f, 0.25f)
        );

        // Show buttons without fading.
        sequence.InsertCallback(buttonDelay, () =>
        {
            controls.gameObject.SetActive(true);
        });

        // Red button overshoot.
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

        // Green button overshoot.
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

        // Disable regular stars during the spin.
        SetStarsEnabled(false);

        // Keep all post-spin effects disabled.
        ResetPostSpinVFX();

        controls.interactable = false;
        controls.blocksRaycasts = false;
        controls.gameObject.SetActive(false);

        stickerRect.position = finalPosition;
        stickerRect.localScale = finalScale;
        stickerRect.localRotation = finalRotation;

        // Include any newly added crowns.
        ApplyCrownMaterial();

        // Turn the sticker and crowns white
        // immediately before the first spin.
        SetSpinShine(true);

        sequence = DOTween.Sequence();

        float currentTime = 0f;

        float currentSpinDuration =
            Mathf.Max(0.01f, initialSpinDuration);

        int spins = Mathf.Max(12, totalSpins);

        for (int i = 1; i <= spins; i++)
        {
            float targetScale = 1f;

            // Spins 9-11: gradually shrink.
            if (i >= 9 && i <= 11)
            {
                float progress = (i - 8f) / 3f;

                targetScale = Mathf.Lerp(
                    1f,
                    minimumScale,
                    progress
                );
            }
            // Spin 12 onwards: grow to 125%.
            else if (i >= 12)
            {
                targetScale = enlargedScale;
            }

            float halfDuration =
                currentSpinDuration * 0.5f;

            // First half: sticker becomes thin.
            sequence.Insert(
                currentTime,
                stickerRect.DOScaleX(
                    finalScale.x * targetScale * 0.01f,
                    halfDuration
                ).SetEase(Ease.InCubic)
            );

            // Second half: sticker expands again.
            sequence.Insert(
                currentTime + halfDuration,
                stickerRect.DOScaleX(
                    finalScale.x * targetScale,
                    halfDuration
                ).SetEase(Ease.OutCubic)
            );

            // Smooth vertical scaling.
            sequence.Insert(
                currentTime,
                stickerRect.DOScaleY(
                    finalScale.y * targetScale,
                    currentSpinDuration
                ).SetEase(Ease.InOutSine)
            );

            currentTime += currentSpinDuration;

            // Accelerate the next rotation.
            currentSpinDuration = Mathf.Max(
                minimumSpinDuration,
                currentSpinDuration * spinAcceleration
            );
        }

        sequence.OnComplete(() =>
        {
            stickerRect.localScale =
                finalScale * enlargedScale;

            // Restore original sticker and crown appearance.
            SetSpinShine(false);

            state = StickerState.WaitingForReturn;

            // Re-enable regular star components.
            SetStarsEnabled(true);

            // Enable all post-spin VFX.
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

                // Close normally before confirmation.
                gameObject.SetActive(false);
                break;

            case StickerState.WaitingForReturn:

                // After confirmation, start slow return.
                StartSpinningReturn();
                break;

            // Ignore clicks during animations.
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

        // Disable all VFX during the return animation.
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

        // Animate movement, shrinking and spinning.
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

                    // Move toward original position.
                    stickerRect.position =
                        Vector3.LerpUnclamped(
                            startPosition,
                            targetPosition,
                            movementProgress
                        );

                    // Gradually shrink.
                    Vector3 currentScale =
                        Vector3.LerpUnclamped(
                            startScale,
                            targetScale,
                            movementProgress
                        );

                    // Simulated Y-axis card flips.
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

            state = StickerState.Closed;

            // Disable overlay after return completes.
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

        // Update the shared runtime material.
        spinShineMaterial.SetFloat(
            ShineAmountID,
            shineAmount
        );

        // Update the sticker's rendered material.
        UpdateRenderedShine(
            overlaySticker,
            shineAmount
        );

        if (crownContainer == null)
            return;

        // Update all crowns, including inactive ones.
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

        // Unity UI may use a separate rendered material
        // when the Image is affected by a Mask.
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
        // Play Firefly Poof.
        if (fireflyPoof != null)
        {
            fireflyPoof.gameObject.SetActive(true);

            fireflyPoof.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            fireflyPoof.Play(true);
        }

        // Enable Shine Down.
        if (shineDownImage != null)
            shineDownImage.SetActive(true);

        // Enable Sparkle.
        if (sparkleVFX != null)
            sparkleVFX.SetActive(true);

        // Enable Circle.
        if (circleVFX != null)
            circleVFX.SetActive(true);

        // Enable Star Shine.
        if (starShineVFX != null)
            starShineVFX.SetActive(true);
    }

    private void ResetPostSpinVFX()
    {
        // Stop and hide Firefly Poof.
        if (fireflyPoof != null)
        {
            fireflyPoof.Stop(
                true,
                ParticleSystemStopBehavior.StopEmittingAndClear
            );

            fireflyPoof.gameObject.SetActive(false);
        }

        // Disable Shine Down.
        if (shineDownImage != null)
            shineDownImage.SetActive(false);

        // Disable Sparkle.
        if (sparkleVFX != null)
            sparkleVFX.SetActive(false);

        // Disable Circle.
        if (circleVFX != null)
            circleVFX.SetActive(false);

        // Disable Star Shine.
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

        // Reset all VFX for the next opening.
        SetSpinShine(false);
        SetStarsEnabled(false);
        ResetPostSpinVFX();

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

        // Restore controls for next opening.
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

        // Clean up the runtime material instance.
        if (spinShineMaterial != null)
        {
            Destroy(spinShineMaterial);
        }
    }
}
