using NUnit.Framework;
using UnityEngine;

// The end credits: the roll of names under the title banner, the folk's stickers down the edges,
// and the fade to black that hands back to the title screen.
public class EndCreditsTests
{
    [TearDown]
    public void TearDown() => EndCredits.Cancel();

    [Test]
    public void TheCreditsAreTheTeamUnderTheGamesTitle()
    {
        Assert.AreEqual(TitleBanner.Title, EndCredits.GameTitle, "The roll opens with the title screen's banner.");
        Assert.AreEqual("THANK YOU FOR PLAYING", EndCredits.Thanks, "And ends with the thank-you.");
        CollectionAssert.AreEqual(new[]
        {
            ("Programmers:", "Ted Sha\nEshan Agarwal"),
            ("3D Artist:", "Xander Kucsak"),
            ("Artists:", "Alex Wilkins\nMaxwell Hite"),
            ("Special Guest Artist:", "Reece Parrish"),
            ("Music & SFX:", "Brayden Asher\nNathan Tamassia\nWyatt Leeth"),
        }, EndCredits.Credits);
        for (int i = 0; i < EndCredits.Credits.Length; i++)
        {
            var (role, names) = EndCredits.Credits[i];
            foreach (char c in role + " " + names.Replace("\n", "") + EndCredits.Thanks)
                Assert.IsTrue(PixelFont.HasGlyph(c), "The pixel font can write '" + c + "'.");
            Assert.IsFalse(names.Contains(","), "One name a line, not a list.");
            // Clear of the stickers down the edges (they reach about a fifth of the way in).
            Assert.LessOrEqual(EndCredits.CreditWidth(i), 200, role + " fits between the stickers.");
            Assert.AreEqual(PixelFont.CapHeight + (names.Split('\n').Length - 1) * PixelFont.LineHeight, EndCredits.CreditHeight(i),
                "A line for each name.");
        }
    }

    // Settled, each sticker rocks the other way every 0.75 s, neighbours in opposite step.
    [Test]
    public void TheStickersRockLeftAndRightEveryThreeQuartersOfASecond()
    {
        Assert.AreEqual(0.75f, EndCredits.StickerRock);
        float slant = EndCredits.StickerAngle(0, 0, -1f);
        Assert.AreEqual(slant, EndCredits.StickerAngle(0, 0, 0f), 1e-4f, "Still as it lands.");
        float first = EndCredits.StickerAngle(0, 0, EndCredits.StickerRock * 0.5f);
        float second = EndCredits.StickerAngle(0, 0, EndCredits.StickerRock * 1.5f);
        float third = EndCredits.StickerAngle(0, 0, EndCredits.StickerRock * 2.5f);
        Assert.AreEqual(slant + EndCredits.RockAngle, first, 1e-3f);
        Assert.AreEqual(slant - EndCredits.RockAngle, second, 1e-3f, "Then the other way...");
        Assert.AreEqual(first, third, 1e-3f, "...and back.");
        float neighbour = EndCredits.StickerAngle(1, 1, EndCredits.StickerRock * 0.5f) - EndCredits.StickerAngle(1, 1, -1f);
        Assert.AreEqual(-EndCredits.RockAngle, neighbour, 1e-3f, "Its neighbour tips the other way.");
    }

    // Every one of the folk gets a die-cut sticker: the art on white paper cut round its shape, so its
    // corners are clear, point-filtered like the rest of the pixel art.
    [Test]
    public void EachOfTheFolkIsADieCutSticker()
    {
        EndCredits credits = EndCredits.Show();
        Assert.AreEqual(EndCredits.StickerFolk.Length, credits.Stickers.Count, "A sticker for each of the folk.");
        foreach (Texture2D sticker in credits.Stickers)
        {
            Assert.AreEqual(FilterMode.Point, sticker.filterMode);
            Color32[] texels = sticker.GetPixels32();
            Assert.AreEqual(0, texels[0].a, sticker.name + ": its corner is cut away.");
            int paper = 0, clear = 0;
            foreach (Color32 c in texels)
            {
                if (c.a == 0) clear++;
                else if (c.r >= 240 && c.g >= 240 && c.b >= 230) paper++;
            }
            Assert.Greater(paper, 0, sticker.name + " has a white border.");
            Assert.Greater(clear, 0);
        }
    }

    // The roll rises until the last credit is past the middle, then fades to black, holds, and goes on.
    // The roll rises until the thank-you sits in the middle, holds it, then fades to black, holds
    // black, and goes on.
    [Test]
    public void TheRollRisesToTheThankYouHoldsThenFadesToBlackAndGoesOn()
    {
        bool went = false;
        EndCredits credits = EndCredits.Show(() => went = true);
        Assert.IsTrue(EndCredits.IsShowing);
        credits.Tick(1f);
        Assert.Greater(credits.Scroll, 0f, "It rises.");
        Assert.IsFalse(credits.Stopped);
        Assert.IsFalse(credits.AtEnd);
        Assert.AreEqual(0f, credits.Blackness);
        for (int i = 0; i < 2000 && !credits.Stopped; i++) credits.Tick(0.05f);
        Assert.IsTrue(credits.Stopped, "It stops with the thank-you in the middle.");
        float risen = credits.Scroll;
        credits.Tick(EndCredits.ThanksHold * 0.5f);
        Assert.AreEqual(risen, credits.Scroll, "And holds it there...");
        Assert.IsFalse(credits.AtEnd, "...a moment.");
        credits.Tick(EndCredits.ThanksHold * 0.5f + 0.01f);
        Assert.IsTrue(credits.AtEnd, "Then it fades.");
        credits.Tick(EndCredits.FadeOut * 0.5f);
        Assert.AreEqual(0.5f, credits.Blackness, 0.05f, "Fading to black.");
        Assert.IsFalse(went);
        credits.Tick(EndCredits.FadeOut * 0.5f);
        Assert.AreEqual(1f, credits.Blackness, 1e-4f, "Black.");
        Assert.IsFalse(went, "It holds black a moment.");
        credits.Tick(EndCredits.BlackHold + 0.01f);
        Assert.IsTrue(went, "Then on to the title screen.");
        Assert.IsFalse(EndCredits.IsShowing);
    }

    [Test]
    public void AKeyOrClickSkipsStraightToTheFade()
    {
        bool went = false;
        EndCredits credits = EndCredits.Show(() => went = true);
        credits.Tick(0.1f, true);
        Assert.IsFalse(credits.AtEnd, "Not the moment it opens.");
        credits.Tick(0.5f);
        credits.Tick(0.01f, true);
        Assert.IsTrue(credits.AtEnd, "Straight to the fade.");
        credits.Tick(EndCredits.FadeOut + EndCredits.BlackHold + 0.01f);
        Assert.IsTrue(went);
    }

    [Test]
    public void CancellingTakesItDownWithoutGoingOn()
    {
        bool went = false;
        EndCredits.Show(() => went = true);
        EndCredits.Cancel();
        Assert.IsFalse(EndCredits.IsShowing);
        Assert.IsFalse(went);
    }
}
