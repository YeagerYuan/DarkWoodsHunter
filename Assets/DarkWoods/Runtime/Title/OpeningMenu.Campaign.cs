using UnityEngine;
using UnityEngine.UI;
using Difficulty = DarkWoods.CampaignSettings.Difficulty;

namespace DarkWoods.Opening
{
    public sealed partial class OpeningMenu
    {
        // Share the authored chapter layout and its mouse, keyboard and gamepad navigation.
        // Keep the four serialized pages intact for the title layout editor and both ending shots.
        Sheet chapterSheet;
        Entry extraRow;
        Vector2 pagePosition, returnPosition;
        Text heading, subtitle;
        bool hasSave, choosing;
        Difficulty? pendingMode;

        void StartCampaign()
        {
            hasSave = ChapterEntry.HasSave();
            pendingMode = null;
            if (hasSave) Show(Page.章节选择);
            else ChooseDifficulty();
        }

        void ChooseDifficulty()
        {
            pendingMode = null;
            choosing = true;
            Show(Page.章节选择);
            Selected = 1;
            Refresh();
        }

        void SelectMode(ActionId action)
        {
            if (!choosing) return;
            pendingMode = action switch
            {
                ActionId.大师模式 => Difficulty.大师模式,
                ActionId.剧情模式 => Difficulty.剧情模式,
                _ => Difficulty.普通模式
            };
            choosing = false;
            Show(Page.章节选择);
        }

        bool BackFromChapters()
        {
            if (pendingMode.HasValue) { ChooseDifficulty(); return true; }
            if (!choosing) return false;
            choosing = false;
            if (!hasSave) return false;
            Show(Page.章节选择);
            return true;
        }

        void ConfigureChapters()
        {
            var source = pages[(int)Page.章节选择];
            var first = source.items[0];
            var second = source.items[1];
            var backRow = source.items[2];
            if (extraRow == null)
            {
                heading = source.rect.GetChild(0).GetComponent<Text>();
                subtitle = source.rect.GetChild(1).GetComponent<Text>();
                pagePosition = source.rect.anchoredPosition;
                returnPosition = backRow.rect.anchoredPosition;
                var row = Instantiate(second.rect, source.rect, false);
                row.name = "难度与新游戏";
                Image Copy(Image original) => row.GetChild(original.transform.GetSiblingIndex()).GetComponent<Image>();
                extraRow = new Entry
                {
                    rect = row, label = row.GetComponentInChildren<Text>(true),
                    bar = Copy(second.bar), pip = Copy(second.pip), rail = Copy(second.rail)
                };
                chapterSheet = new Sheet { rect = source.rect };
            }
            var offset = second.rect.anchoredPosition - first.rect.anchoredPosition;
            bool expanded = choosing || (hasSave && !pendingMode.HasValue);
            // Centre the extra row in the existing space between the title and the orchid.
            source.rect.anchoredPosition = expanded ? pagePosition - offset * .5f : pagePosition;
            extraRow.rect.anchoredPosition = second.rect.anchoredPosition + offset;
            extraRow.rect.gameObject.SetActive(expanded);
            backRow.rect.anchoredPosition = expanded ? returnPosition + offset : returnPosition;
            chapterSheet.items = expanded ? new[] { first, second, extraRow, backRow } : source.items;

            void Mode(Entry row, ActionId action, Difficulty mode)
            {
                row.action = action;
                row.label.text = $"{mode}　　 {CampaignSettings.Health(mode)} HP";
            }
            if (choosing)
            {
                heading.text = "选择难度";
                subtitle.text = "D I F F I C U L T Y";
                Mode(first, ActionId.大师模式, Difficulty.大师模式);
                Mode(second, ActionId.普通模式, Difficulty.普通模式);
                Mode(extraRow, ActionId.剧情模式, Difficulty.剧情模式);
                backRow.label.text = hasSave ? "返回章节选择" : "返回主菜单";
                return;
            }
            heading.text = "章节选择";
            var mode = pendingMode ?? ChapterEntry.SavedMode;
            subtitle.text = mode == Difficulty.旧存档 ? "C H A P T E R S" : mode.ToString();
            first.action = ActionId.序章;
            first.label.text = "序章  ·  斯瓦尔巴";
            second.action = ActionId.港区;
            extraRow.action = ActionId.新游戏;
            extraRow.label.text = "新游戏";
            backRow.label.text = pendingMode.HasValue ? "返回难度选择" : "返回主菜单";
        }
    }
}
