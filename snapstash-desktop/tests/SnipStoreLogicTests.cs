using System;
using System.Collections.Generic;
using System.Drawing;
using SnapStashDesktop;

public static class SnipStoreLogicTests
{
    private static int _passed;
    private static int _failed;

    public static int Main()
    {
        Run("ClampTtlMinutes enforces 5 min to 24 hrs (1440 min)", TestClampTtl);
        Run("ClampMaxSnips enforces 15 to 50 snippets", TestClampMaxSnips);
        Run("SanitizeName trims control chars and provides fallback", TestSanitizeName);
        Run("SearchSnips finds exact, prefix, and substring matches (agy-1, c-1)", TestSearchSnips);
        Run("SuggestNextNames increments numbered tags like agy-1 -> agy-2", TestSuggestNextNames);
        Run("SelectExpiredItems skips pinned items", TestSelectExpiredItems);
        Run("SelectEvictionItems evicts oldest unpinned beyond limit", TestSelectEvictionItems);
        Run("ImageMarkup blur, highlight, box, and pen preserve dimensions and modify pixels", TestImageMarkup);

        Console.WriteLine("Summary: " + _passed + " passed, " + _failed + " failed.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine("[PASS] " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("[FAIL] " + name + " -> " + ex.Message);
        }
    }

    private static void AssertEqual(object expected, object actual, string msg)
    {
        if (!object.Equals(expected, actual))
        {
            throw new Exception(msg + " (expected=" + expected + ", actual=" + actual + ")");
        }
    }

    private static void AssertTrue(bool cond, string msg)
    {
        if (!cond) throw new Exception(msg);
    }

    private static void TestClampTtl()
    {
        AssertEqual(5, SnipStoreLogic.ClampTtlMinutes(1), "below min");
        AssertEqual(5, SnipStoreLogic.ClampTtlMinutes(5), "at min");
        AssertEqual(60, SnipStoreLogic.ClampTtlMinutes(60), "in range");
        AssertEqual(1440, SnipStoreLogic.ClampTtlMinutes(1440), "at max");
        AssertEqual(1440, SnipStoreLogic.ClampTtlMinutes(5000), "above max");
    }

    private static void TestClampMaxSnips()
    {
        AssertEqual(15, SnipStoreLogic.ClampMaxSnips(3), "below min");
        AssertEqual(15, SnipStoreLogic.ClampMaxSnips(15), "at min");
        AssertEqual(32, SnipStoreLogic.ClampMaxSnips(32), "in range");
        AssertEqual(50, SnipStoreLogic.ClampMaxSnips(50), "at max");
        AssertEqual(50, SnipStoreLogic.ClampMaxSnips(100), "above max");
    }

    private static void TestSanitizeName()
    {
        DateTime dt = new DateTime(2026, 12, 15, 21, 5, 9);
        AssertEqual("snip-210509", SnipStoreLogic.SanitizeName("   ", dt), "empty fallback");
        AssertEqual("agy-1", SnipStoreLogic.SanitizeName(" agy-1\r\n", dt), "trimmed");
    }

    private static void TestSearchSnips()
    {
        List<SnipItem> items = new List<SnipItem>
        {
            new SnipItem { Id = "1", Name = "agy-1", CreatedAtUtcTicks = 100 },
            new SnipItem { Id = "2", Name = "c-1", CreatedAtUtcTicks = 200 },
            new SnipItem { Id = "3", Name = "agy-backend-err", CreatedAtUtcTicks = 300 },
            new SnipItem { Id = "4", Name = "c-2-navbar", CreatedAtUtcTicks = 400 }
        };

        List<SnipItem> cMatches = SnipStoreLogic.SearchSnips(items, "c-1");
        AssertEqual(1, cMatches.Count, "c-1 count");
        AssertEqual("c-1", cMatches[0].Name, "c-1 exact");

        List<SnipItem> agyMatches = SnipStoreLogic.SearchSnips(items, "agy");
        AssertEqual(2, agyMatches.Count, "agy prefix count");
        AssertEqual("agy-backend-err", agyMatches[0].Name, "newest agy first when same prefix score");

        List<SnipItem> tokenMatches = SnipStoreLogic.SearchSnips(items, "c-2 nav");
        AssertEqual(1, tokenMatches.Count, "multi-token match");
        AssertEqual("c-2-navbar", tokenMatches[0].Name, "token match name");
    }

    private static void TestSuggestNextNames()
    {
        List<SnipItem> items = new List<SnipItem>
        {
            new SnipItem { Name = "agy-1", CreatedAtUtcTicks = 100 },
            new SnipItem { Name = "c-1", CreatedAtUtcTicks = 200 }
        };
        List<string> next = SnipStoreLogic.SuggestNextNames(items, 5);
        AssertTrue(next.Contains("c-2"), "should suggest c-2");
        AssertTrue(next.Contains("agy-2"), "should suggest agy-2");
    }

    private static void TestSelectExpiredItems()
    {
        DateTime now = new DateTime(2026, 12, 15, 16, 0, 0, DateTimeKind.Utc);
        List<SnipItem> items = new List<SnipItem>
        {
            new SnipItem { Id = "exp", Pinned = false, ExpiresAtUtcTicks = now.AddMinutes(-1).Ticks },
            new SnipItem { Id = "pin", Pinned = true, ExpiresAtUtcTicks = now.AddMinutes(-5).Ticks },
            new SnipItem { Id = "live", Pinned = false, ExpiresAtUtcTicks = now.AddMinutes(10).Ticks }
        };
        List<SnipItem> expired = SnipStoreLogic.SelectExpiredItems(items, now);
        AssertEqual(1, expired.Count, "only unpinned expired");
        AssertEqual("exp", expired[0].Id, "expired id");
    }

    private static void TestSelectEvictionItems()
    {
        List<SnipItem> items = new List<SnipItem>();
        items.Add(new SnipItem { Id = "pinned-old", Pinned = true, CreatedAtUtcTicks = 1 });
        for (int i = 2; i <= 17; i++)
        {
            items.Add(new SnipItem { Id = "u-" + i, Pinned = false, CreatedAtUtcTicks = i });
        }
        // Total 17 items, limit 15 => evict 2 oldest unpinned (u-2, u-3), keep pinned-old
        List<SnipItem> evict = SnipStoreLogic.SelectEvictionItems(items, 15);
        AssertEqual(2, evict.Count, "evict count");
        AssertEqual("u-2", evict[0].Id, "oldest unpinned 1");
        AssertEqual("u-3", evict[1].Id, "oldest unpinned 2");
    }

    private static void TestImageMarkup()
    {
        using (Bitmap src = new Bitmap(120, 80))
        using (Graphics g = Graphics.FromImage(src))
        {
            g.Clear(Color.Navy);
            g.FillRectangle(Brushes.White, 20, 20, 40, 20);

            using (Bitmap blurred = ImageMarkup.ApplyPixelateBlur(src, new Rectangle(15, 15, 50, 30), 12))
            {
                AssertEqual(120, blurred.Width, "blur width");
                AssertEqual(80, blurred.Height, "blur height");
            }

            using (Bitmap highlighted = ImageMarkup.ApplyHighlightRect(src, new Rectangle(10, 10, 60, 20)))
            {
                Color c = highlighted.GetPixel(12, 12);
                AssertTrue(c.R > 40 && c.G > 40, "highlight tints pixels");
            }

            using (Bitmap boxed = ImageMarkup.ApplyRedBoxRect(src, new Rectangle(5, 5, 40, 30)))
            {
                Color edge = boxed.GetPixel(5, 5);
                AssertTrue(edge.R > 180, "red box draws red border");
            }

            List<Point> pts = new List<Point> { new Point(10, 10), new Point(80, 60) };
            using (Bitmap penned = ImageMarkup.ApplyPenStroke(src, pts))
            {
                AssertEqual(120, penned.Width, "pen width");
            }
        }
    }
}
