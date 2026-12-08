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
            ("Programmers:", "Ted, Eshan"),
            ("3D Artist:", "Xander"),
            ("Artists:", "Alex, Max"),
            ("Special Guest Artist:", "Reece"),
        }, EndCredits.Credits);
        foreach (var (role, names) in EndCredits.Credits)
            foreach (char c in role + " " + names + EndCredits.Thanks)
                Assert.IsTrue(PixelFont.HasGlyph(c), "The pixel font can write '" + c + "'.");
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
