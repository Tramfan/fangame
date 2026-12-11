using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-950)]
[DisallowMultipleComponent]
public sealed class StageDialoguePlayer : MonoBehaviour
{
    [SerializeField] private PlayerInputSource inputSource;
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text bodyText;
      [UnityEngine.Serialization.FormerlySerializedAs("portraitImage")]
    [SerializeField] private Image leftPortraitImage;
    [SerializeField] private Image rightPortraitImage;

    [SerializeField, Range(0f, 1f)]
    private float inactivePortraitBrightness = 0.72f;

    private StageDialogue.Line[] activeLines;
     private UnityEngine.Localization.LocalizedString localizedSpeaker;
    private UnityEngine.Localization.LocalizedString localizedText;
    private Action onFinished;
    private int lineIndex;
    private bool wasAdvanceHeld;
    private bool waitingForInitialRelease;
    private bool waitingForFinalRelease;

    private void Awake()
    {
        if (inputSource == null || dialoguePanel == null ||
            speakerText == null || bodyText == null ||
            transform.IsChildOf(dialoguePanel.transform))
        {
            Debug.LogError(
                "Assign dialogue references and place Stage Dialogue Player outside its panel.",
                this
            );

            enabled = false;
            return;
        }

        dialoguePanel.SetActive(false);
    }

    public bool TryPlay(StageDialogue dialogue, Action completed)
    {
        if (!isActiveAndEnabled || activeLines != null ||
            dialogue == null || dialogue.Lines == null || dialogue.Lines.Length == 0)
        {
            return false;
        }

        activeLines = dialogue.Lines;
        onFinished = completed;
        lineIndex = 0;
        wasAdvanceHeld = false;
        waitingForInitialRelease = true;
        waitingForFinalRelease = false;

        inputSource.GameplayInputBlocked = true;
   if (leftPortraitImage != null)
        {
            leftPortraitImage.sprite = dialogue.LeftPortrait;
        }

        if (rightPortraitImage != null)
        {
            rightPortraitImage.sprite = dialogue.RightPortrait;
        }
        ShowLine();
        dialoguePanel.SetActive(true);
        return true;
    }

    private void FixedUpdate()
    {
        if (activeLines == null)
        {
            return;
        }

        // Для діалогу читаємо введення, яке записує реплей.
        bool advanceHeld = (inputSource.CurrentButtons & PlayerInputButtons.Shoot) != 0;
        bool advancePressed = advanceHeld && !wasAdvanceHeld;
        wasAdvanceHeld = advanceHeld;

        if (waitingForInitialRelease)
        {
            waitingForInitialRelease = advanceHeld;
            return;
        }

        if (waitingForFinalRelease)
        {
            if (!advanceHeld)
            {
                Action completed = onFinished;
                Close();
                completed?.Invoke();
            }

            return;
        }

        if (!advancePressed)
        {
            return;
        }

        if (lineIndex + 1 == activeLines.Length)
        {
            // Повертаємо керування після відпускання кнопки пострілу.
            waitingForFinalRelease = true;
            return;
        }

        lineIndex++;
        ShowLine();
    }

           private void ShowLine()
    {
        UnbindLocalizedText();

        StageDialogue.Line line = activeLines[lineIndex];

        speakerText.text = line.Speaker;
        bodyText.text = line.Text;

        localizedSpeaker = line.LocalizedSpeaker;
        localizedText = line.LocalizedText;

        if (localizedSpeaker != null && !localizedSpeaker.IsEmpty)
        {
            localizedSpeaker.StringChanged += SetSpeakerText;
        }

        if (localizedText != null && !localizedText.IsEmpty)
        {
            localizedText.StringChanged += SetBodyText;
        }

        bool leftIsSpeaking = line.Side == StageDialogue.SpeakerSide.Left;
        Image speakingPortrait = leftIsSpeaking ? leftPortraitImage : rightPortraitImage;

        if (speakingPortrait != null && line.Portrait != null)
        {
            speakingPortrait.sprite = line.Portrait;
        }

        UpdatePortraitBrightness(leftPortraitImage, leftIsSpeaking);
        UpdatePortraitBrightness(rightPortraitImage, !leftIsSpeaking);
    }

    private void SetSpeakerText(string value)
    {
        speakerText.text = value;
    }

    private void SetBodyText(string value)
    {
        bodyText.text = value;
    }

    private void UnbindLocalizedText()
    {
        if (localizedSpeaker != null)
        {
            localizedSpeaker.StringChanged -= SetSpeakerText;
            localizedSpeaker = null;
        }

        if (localizedText != null)
        {
            localizedText.StringChanged -= SetBodyText;
            localizedText = null;
        }
    }

    private void UpdatePortraitBrightness(Image image, bool isSpeaking)
    {
        if (image == null)
        {
            return;
        }

        image.enabled = image.sprite != null;

        float brightness = isSpeaking ? 1f : inactivePortraitBrightness;
        image.color = new Color(brightness, brightness, brightness, image.color.a);
    }

    private void OnDisable()
    {
        if (activeLines != null)
        {
            Close();
        }
    }

    private void Close()
    {
          UnbindLocalizedText();
        activeLines = null;
        onFinished = null;

        if (inputSource != null)
        {
            inputSource.GameplayInputBlocked = false;
        }

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }
    }
}