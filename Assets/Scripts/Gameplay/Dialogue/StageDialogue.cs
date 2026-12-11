using System;
using UnityEngine;
using UnityEngine.Localization;

[CreateAssetMenu(fileName = "StageDialogue", menuName = "Fangame/Stage Dialogue")]
public sealed class StageDialogue : ScriptableObject
{
    public enum SpeakerSide
    {
        Left,
        Right
    }

    [Serializable]
    public struct Line
    {
        public SpeakerSide Side;
        public string Speaker;

        [TextArea(2, 6)]
        public string Text;

         public LocalizedString LocalizedSpeaker;
        public LocalizedString LocalizedText;

        public Sprite Portrait;
    }

    [SerializeField] private Sprite leftPortrait;
    [SerializeField] private Sprite rightPortrait;
    [SerializeField] private Line[] lines = Array.Empty<Line>();

    public Sprite LeftPortrait => leftPortrait;
    public Sprite RightPortrait => rightPortrait;
    public Line[] Lines => lines;
}