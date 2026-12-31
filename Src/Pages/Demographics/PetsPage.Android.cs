using System.Xml.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Appium;

namespace Shoppix.MobileApp.Automation.Pages.Demographics;

/// <summary>
/// Android Pets (Compose; discovery dp/p01_pets, p20_*, p30_q2, PB2, PB3, P19). A question is a TextView followed by its
/// field: a number is an EditText whose two child Views are the up and down arrows (the down arrow is disabled at 0); a
/// list is a View holding an EditText (the choice, or a "Select age" / "Select size" hint inside it) and a Button that
/// opens the list, whose options are Views with a TextView inside the same View. Only what is on screen is in the tree.
/// </summary>
public sealed class PetsPageAndroid : PetsPage
{
    public PetsPageAndroid(AppiumDriver driver) : base(driver)
    {
    }

    private static string QuestionPath(string question) => $"//android.widget.TextView[@text={XPathText(question)}]";

    private static string ListPath(string question) => $"{QuestionPath(question)}/following-sibling::android.view.View[1]";

    // The "Select age" / "Select size" hint is a View with a TextView inside the EditText (Android 14.0.0): not an option.
    private static string OptionsPath(string question) =>
        $"{ListPath(question)}//android.view.View[android.widget.TextView][not(ancestor::android.widget.EditText)]";

    // The count questions (dogs / cats) are followed by a ScrollView holding their field in Android 14.0.0 (1798445344),
    // the follow-up number by the field itself (probe pb p05-p06); following:: is refused by UiAutomator2's XPath. Only a
    // direct child counts: once scrolled away, the first EditText inside would be a follow-up list (run dm_abs_v14_4).
    private static string NumberPath(string question) =>
        $"({QuestionPath(question)}/following-sibling::*[1][self::android.widget.EditText] | " +
        $"{QuestionPath(question)}/following-sibling::*[1]/android.widget.EditText)[1]";

    protected override By NumberField(string question) => AppiumBy.XPath(NumberPath(question));

    protected override By Arrow(string question, bool up) =>
        AppiumBy.XPath($"{NumberPath(question)}//android.view.View[contains(@content-desc,'{(up ? "_button_increment" : "_button_decrement")}')]");

    /// <summary>
    /// A tap on the arrow icon itself: the arrow nodes do not line up with the icons (the up node lies above the field, so
    /// clicking it does nothing). Icons at 37% / 64% of the field height, 72 px (of 1080) left of its right edge
    /// (screenshot pets_arrow_185700; probe pp 10/12/2026: up 1 -> 2, down 2 -> 1 -> 0, down at 0 stays 0).
    /// </summary>
    protected override void PressArrow(string question, bool up)
    {
        var field = Find(NumberField(question), 6);
        if (ParseBounds(Attr(field, "bounds")) is not { } b)
        {
            Find(Arrow(question, up), 4).Click();
            return;
        }

        var width = ScreenSize().Width;
        var height = b.Y2 - b.Y1;
        TapXy(b.X2 - width * 72 / 1080, b.Y1 + height * (up ? 37 : 64) / 100);
    }

    protected override By ListField(string question) => AppiumBy.XPath($"{ListPath(question)}//android.widget.EditText");

    protected override string ListValue(AppiumElement field) => Attr(field, "text") ?? "";

    protected override List<PetAnswer> ReadQuestionValues()
    {
        ScrollQuestionToTop();
        var found = new List<PetAnswer>();
        var previous = "";
        var dragged = false;
        var (_, height) = ScreenSize();
        for (var pass = 0; pass < 5; pass++)
        {
            var doc = XDocument.Parse(PageSource());
            foreach (var text in doc.Descendants().Where(e => e.Name.LocalName == "android.widget.TextView"))
            {
                if (KnownQuestion((string?)text.Attribute("text") ?? "") is not { } question || found.Any(f => f.Question == question))
                {
                    continue;
                }

                // The field below a question at the bottom edge may not be in the tree yet: read it on the next screen.
                var field = text.ElementsAfterSelf().FirstOrDefault();
                if (field is null)
                {
                    continue;
                }

                var edit = field.Name.LocalName == "android.widget.EditText"
                    ? field
                    : field.Descendants().FirstOrDefault(d => d.Name.LocalName == "android.widget.EditText");
                found.Add(new PetAnswer(question, ((string?)edit?.Attribute("text") ?? "").Trim()));
            }

            var content = doc.Descendants()
                .Where(e => e.Name.LocalName is "android.widget.TextView" or "android.widget.EditText")
                .Select(e => ParseBounds((string?)e.Attribute("bounds")))
                .Where(b => b is { } x && x.Y1 < height * 0.84)
                .Select(b => b!.Value.Y2).DefaultIfEmpty(0).Max();
            var key = string.Join("|", found.Select(f => f.Question));
            // Android 14.0.0: the answers scroll in a ScrollView ending above the bottom buttons, so a list can go on below
            // content that ends well under 80% of the height (run dm_abs_v14_2 missed the dog size questions).
            if (content < ContentBottom() - height * 11 / 100 || (pass > 0 && key == previous))
            {
                break;
            }

            previous = key;
            DragUp(height * 40 / 100);
            dragged = true;
        }

        if (dragged)
        {
            ScrollQuestionToTop();
        }

        return found;
    }

    /// <summary>
    /// Scrolled to the question when it is not on screen; a list question is moved near the top (room for its open list, up
    /// to six options), a number field only when it is cut by the bottom buttons.
    /// </summary>
    protected override bool RevealQuestion(string question, bool roomBelow)
    {
        var label = AppiumBy.XPath(QuestionPath(question));
        var element = FindAll(label).FirstOrDefault();
        if (element is null)
        {
            ScrollQuestionToTop();
            element = FindAll(label).FirstOrDefault();
            if (element is null && SwipeUpUntilShown(label, 4))
            {
                element = FindAll(label).FirstOrDefault();
            }

            if (element is null)
            {
                return false;
            }
        }

        var (_, height) = ScreenSize();
        var bounds = ParseBounds(Attr(element, "bounds"));
        if (bounds is not { } b)
        {
            return true;
        }

        // Android 14.0.0: the dogs / cats question stays on screen while its field scrolls away with the answers.
        if (!roomBelow && !Present(NumberField(question)))
        {
            ScrollQuestionToTop();
            return true;
        }

        var top = ContentTop();
        if (roomBelow && b.Y1 > height * 0.22)
        {
            // Up to seven options open below the field: the question goes near the top so the whole list fits on screen.
            DragUp(b.Y1 - top);
        }
        else if (!roomBelow && b.Y2 > height * 0.66)
        {
            DragUp(b.Y2 - height * 45 / 100);
        }
        else if (b.Y1 < top)
        {
            DragDown(height * 20 / 100);
        }

        return true;
    }

    protected override bool IsListOpen(string question) => Present(AppiumBy.XPath(OptionsPath(question)));

    protected override void ToggleList(string question)
    {
        Find(AppiumBy.XPath($"{ListPath(question)}//android.widget.Button"), 6).Click();
        WaitForSettledScreen();
    }

    /// <summary>The options of the open list; dragged while the list goes on below the screen.</summary>
    protected override List<string> OpenListOptions(string question)
    {
        var options = new List<string>();
        var (_, height) = ScreenSize();
        for (var pass = 0; pass < 3; pass++)
        {
            var doc = XDocument.Parse(PageSource());
            var label = doc.Descendants().FirstOrDefault(e =>
                e.Name.LocalName == "android.widget.TextView" && Same((string?)e.Attribute("text") ?? "", question));
            var list = label?.ElementsAfterSelf().FirstOrDefault();
            if (list is null)
            {
                break;
            }

            foreach (var option in list.Descendants()
                         .Where(d => d.Name.LocalName == "android.view.View" &&
                                     !d.Ancestors().Any(a => a.Name.LocalName == "android.widget.EditText"))
                         .Select(d => d.Elements().FirstOrDefault(c => c.Name.LocalName == "android.widget.TextView"))
                         .Select(t => ((string?)t?.Attribute("text") ?? "").Trim())
                         .Where(t => t.Length > 0 && !options.Contains(t)))
            {
                options.Add(option);
            }

            // Android 14.0.0: the answers scroll inside a ScrollView below the fixed question, so the label must stay below its top.
            var scrollTop = doc.Descendants().Where(e => e.Name.LocalName == "android.widget.ScrollView")
                .Select(e => ParseBounds((string?)e.Attribute("bounds"))).FirstOrDefault(s => s is not null)?.Y1 ?? 0;
            var listTop = Math.Max(ContentTop(), scrollTop + height / 100);
            if (ParseBounds((string?)list.Attribute("bounds")) is not { } b || b.Y2 < height * 0.80
                || ParseBounds((string?)label!.Attribute("bounds")) is not { } top || top.Y1 - listTop < 60)
            {
                break;
            }

            // The list goes on below the screen (the page could not scroll before it opened): moved up as far as its
            // question stays on screen, as the list is found by its question.
            DragUp(top.Y1 - listTop);
        }

        return options;
    }

    protected override void TapListOption(string question, string option)
    {
        var locator = AppiumBy.XPath($"{ListPath(question)}//android.view.View[android.widget.TextView[@text={XPathText(option)}]]");
        for (var i = 0; i < 2 && !Present(locator); i++)
        {
            DragUp(ScreenSize().Height * 30 / 100);
        }

        var element = Find(locator, 6);
        if (!TapElementCenter(element))
        {
            element.Click();
        }

        // A touch action is not waited on by UiAutomator2: wait until the list has closed.
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (watch.Elapsed.TotalSeconds < 3 && IsListOpen(question))
        {
            Thread.Sleep(100);
        }
    }
}
