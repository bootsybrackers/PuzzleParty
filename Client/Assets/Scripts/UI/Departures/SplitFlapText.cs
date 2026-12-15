using System.Collections;
using System.Globalization;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace PuzzleParty.UI.Departures
{
    /// <summary>
    /// A run of split-flap letter tiles (departures board, mockup G1). Text is upper-cased,
    /// stripped of accents (the board has no accented flaps) and padded or cut to the tile count.
    /// Flip() turns each tile that changes through a few random letters before it lands.
    /// </summary>
    public class SplitFlapText : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI[] letters;

        private const string Flaps = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        private const float StepTime = 0.05f;
        private const float TileStagger = 0.035f;

        public int Length => letters.Length;

        /// <summary>Sets the text at once.</summary>
        public void Set(string text, Color color)
        {
            string target = Normalize(text, letters.Length);
            for (int i = 0; i < letters.Length; i++)
            {
                letters[i].transform.parent.DOKill();
                letters[i].transform.parent.localScale = Vector3.one;
                letters[i].text = target[i].ToString();
                letters[i].color = color;
            }
        }

        /// <summary>Flips to the text; finishes when the last tile has landed.</summary>
        public IEnumerator Flip(string text, Color color, float delay = 0f)
        {
            string target = Normalize(text, letters.Length);
            float longest = 0f;
            for (int i = 0; i < letters.Length; i++)
            {
                TextMeshProUGUI letter = letters[i];
                char to = target[i];
                if (letter.text.Length == 1 && letter.text[0] == to && letter.color == color) continue;

                int steps = to == ' ' ? 2 : Random.Range(4, 8);
                float start = delay + i * TileStagger;
                longest = Mathf.Max(longest, start + steps * StepTime);

                Transform tile = letter.transform.parent;
                tile.DOKill();
                Sequence seq = DOTween.Sequence().SetDelay(start).SetLink(tile.gameObject);
                for (int s = 0; s < steps; s++)
                {
                    bool last = s == steps - 1;
                    seq.AppendCallback(() =>
                    {
                        letter.text = (last ? to : Flaps[Random.Range(0, Flaps.Length)]).ToString();
                        letter.color = color;
                        tile.localScale = new Vector3(1f, 0.25f, 1f);
                    });
                    seq.Append(tile.DOScaleY(1f, StepTime).SetEase(Ease.OutQuad));
                }
            }
            if (longest > 0f) yield return new WaitForSeconds(longest);
        }

        /// <summary>Upper case, accents removed, padded with spaces / cut to length.</summary>
        public static string Normalize(string text, int length)
        {
            string decomposed = (text ?? "").ToUpperInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(length);
            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                if (sb.Length == length) break;
                sb.Append(c);
            }
            return sb.ToString().PadRight(length);
        }
    }
}
