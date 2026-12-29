using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JCY
{
    /// <summary>
    /// 줄어드는 숫자를 슬롯머신처럼 굴려 보여 준다. 끝자리는 몇 바퀴씩 위로 돌다가 점점 느려지며 멈추고, 앞자리는 바뀔 때만 필요한 만큼 넘어간다.
    /// 굴리는 동안 원래 글자(Text)를 숨기고 그 자리에 대신 보인다. 킬 표시(KillMark_JCY)가 만들어 쓴다.
    /// </summary>
    public class NumberWheel_JCY : MonoBehaviour
    {
        // 한 자리. 위로 빠져나가는 숫자와 아래에서 올라오는 숫자를 함께 보여 준다.
        private class Column
        {
            public Text leaving, coming;
            public int target;   // 멈출 숫자
            public int travel;   // 멈출 때까지 지나가는 칸 수
            public bool isGone;  // 자릿수가 줄어 없어지는 맨 앞자리
        }

        private const float RowScale = 1.15f;   // 글자 크기에 대한 한 칸의 높이
        private const float EdgeSoftness = 0.2f; // 위아래로 흐려지는 정도 (한 칸 높이에 대한 비율)
        private const float EdgeSquash = 0.35f;  // 원판의 가장자리로 갈수록 납작해지는 정도

        private const int ExtraTurns = 2;        // 끝자리가 원래 가야 할 칸 말고 더 도는 바퀴 수
        private const float SlowDown = 2.6f;     // 클수록 처음에 빠르고 끝에서 더 느리다
        private const float StopGap = 0.17f;     // 한 자리 앞의 숫자가 먼저 멈추는 정도 (전체 시간에 대한 비율)
        private const float GoneTime = 0.25f;    // 없어지는 맨 앞자리가 사라지는 시간 (전체 시간에 대한 비율)

        private readonly List<Column> columns = new List<Column>();
        private Text number;
        private float digitWidth, rowHeight;
        private int count;

        public static NumberWheel_JCY Create(Text number, Transform parent)
        {
            var wheel = new GameObject(nameof(NumberWheel_JCY), typeof(RectTransform)) { layer = number.gameObject.layer }.AddComponent<NumberWheel_JCY>();
            wheel.transform.SetParent(parent, false);
            wheel.number = number;
            wheel.rowHeight = number.fontSize * RowScale;
            var mask = wheel.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, Mathf.RoundToInt(wheel.rowHeight * EdgeSoftness));
            return wheel;
        }

        /// <summary>from에서 to까지 굴릴 준비를 한다. leftCenter는 첫 글자의 왼쪽 가운데이고 부모의 좌표이다.</summary>
        public void Begin(int from, int to, float width, Vector2 leftCenter)
        {
            digitWidth = width;
            count = from.ToString().Length;
            while (columns.Count < count) columns.Add(new Column { leaving = CreateDigit(), coming = CreateDigit() });
            int digitsLeft = to.ToString().Length;
            for (int i = 0; i < columns.Count; i++)
            {
                Column column = columns[i];
                int unit = Pow10(i), start = from / unit % 10;
                column.target = to / unit % 10;
                column.isGone = i >= digitsLeft;
                if (column.isGone) column.travel = start;
                else if (from / unit == to / unit) column.travel = 0;
                else column.travel = (start - column.target + 10) % 10 + (i == 0 ? ExtraTurns * 10 : 0);
            }

            var rect = (RectTransform)transform;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(width * (count + 0.5f), rowHeight * 1.3f);
            rect.anchoredPosition = leftCenter;
        }

        /// <summary>progress(0~1)만큼 굴러간 모습을 보인다. 마지막에 멈추는 끝자리가 앞으로 지나갈 칸 수를 돌려준다.</summary>
        public float Show(float progress, Color digitColor)
        {
            float x = 0f, left = 0f;
            for (int i = columns.Count - 1; i >= 0; i--)
            {
                Column column = columns[i];
                float duration = column.isGone ? GoneTime : Mathf.Max(0.4f, 1f - StopGap * i);
                left = column.travel * Mathf.Pow(1f - Mathf.Clamp01(progress / duration), SlowDown);

                // 맨 앞자리가 없어질 때는 폭이 줄며 뒤의 숫자가 당겨진다.
                float presence = i >= count ? 0f : column.isGone ? Mathf.Clamp01(left) : 1f;
                float width = digitWidth * presence;
                Color color = digitColor;
                color.a *= presence;

                int step = Mathf.FloorToInt(left);
                float turn = left - step;
                int digit = column.target + step;
                ShowDigit(column.coming, column.isGone && step == 0 ? "" : (digit % 10).ToString(), x + width * 0.5f, -turn, color);
                ShowDigit(column.leaving, turn > 0f ? ((digit + 1) % 10).ToString() : "", x + width * 0.5f, 1f - turn, color);
                x += width;
            }
            return left;
        }

        private void ShowDigit(Text digit, string text, float x, float row, Color color)
        {
            digit.text = text;
            digit.color = color;
            digit.rectTransform.anchoredPosition = new Vector2(x, row * rowHeight);
            digit.rectTransform.localScale = new Vector3(1f, 1f - EdgeSquash * Mathf.Abs(row), 1f);
        }

        private Text CreateDigit()
        {
            var digit = new GameObject("Digit", typeof(RectTransform)) { layer = gameObject.layer }.AddComponent<Text>();
            RectTransform rect = digit.rectTransform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(number.fontSize, number.rectTransform.rect.height);
            digit.font = number.font;
            digit.fontSize = number.fontSize;
            digit.fontStyle = number.fontStyle;
            digit.alignment = TextAnchor.MiddleCenter;
            digit.horizontalOverflow = HorizontalWrapMode.Overflow;
            digit.verticalOverflow = VerticalWrapMode.Overflow;
            digit.raycastTarget = false;
            return digit;
        }

        private static int Pow10(int power)
        {
            int result = 1;
            for (int i = 0; i < power; i++) result *= 10;
            return result;
        }
    }
}
