using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        Label previousStep;
        IVisualElementScheduledItem hidePreviousStep;

        internal void WarnTutorialTracker() => PlayLine(SonnyDialogue.Load().追踪弹受击);

        internal void ShowPreviousStep()
        {
            const string text = "请先完成上一步操作";
            h.Notice(text);
            if (previousStep == null)
            {
                previousStep = new Label(text) { name = "tutorialPreviousStep", pickingMode = PickingMode.Ignore };
                var style = previousStep.style;
                style.position = Position.Absolute;
                style.top = Length.Percent(60);
                style.left = Length.Percent(50);
                style.translate = new Translate(Length.Percent(-50), 0);
                style.paddingLeft = style.paddingRight = 18;
                style.paddingTop = style.paddingBottom = 8;
                style.fontSize = 18;
                style.color = EndflowerUI.WarnAmber;
                style.backgroundColor = EndflowerUI.ObsidianSoft;
                Frame(previousStep, EndflowerUI.Hairline, 0);
                battle.Add(previousStep);
                hidePreviousStep = previousStep.schedule.Execute(() => Show(previousStep, false));
            }
            Show(previousStep, true);
            hidePreviousStep.ExecuteLater(2000);
        }
    }
}
