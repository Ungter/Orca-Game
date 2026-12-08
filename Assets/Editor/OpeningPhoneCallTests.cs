using NUnit.Framework;
using UnityEngine;

// Ollie's phone call at the start of the opening, without a scene (the boat's hold is in
// OpeningVoyageTests).
public class OpeningPhoneCallTests
{
    private static DialogueInput Escape => new DialogueInput { Choose = -1, Escape = true };

    [Test]
    public void ThePhoneRingsUntilAnsweredThenOlliePlaysThePhoneCallWithThePhoneAsHisPortrait()
    {
        var call = new OpeningPhoneCall(null);
        Assert.IsTrue(call.IsRinging);
        for (int i = 0; i < 120; i++) call.Tick(0.1f, false, DialogueInput.None);
        Assert.IsTrue(call.IsRinging, "It rings until the player answers.");
        Assert.IsFalse(call.Runner.IsActive);

        call.Tick(0.1f, true, DialogueInput.None);
        Assert.AreEqual(OpeningPhoneCall.Phase.Talking, call.CurrentPhase);
        DialogueRunner runner = call.Runner;
        Assert.IsTrue(runner.IsTyping, "Answering doesn't also skip his first words.");
        Assert.AreEqual(Speaker.Ollie, runner.Npc);
        Assert.AreEqual(Speaker.Ollie, runner.CurrentSpeaker);
        Assert.AreEqual("OLLIE", DialoguePortraits.DisplayName(runner.CurrentSpeaker));
        Assert.AreEqual(StoryScript.PhoneCall.Length, runner.LineCount);

        Texture2D phone = Resources.Load<Texture2D>(OpeningPhoneCall.PhoneResource);
        Assert.IsNotNull(phone);
        Portrait portrait = runner.NpcPortrait;
        Assert.AreSame(phone, portrait.Texture, "Ollie's portrait is the phone.");
        Assert.AreEqual(FilterMode.Point, phone.filterMode);
        Assert.AreEqual(2, portrait.Frames);
        Assert.AreEqual(0.5f, portrait.FrameUV(0).yMin - portrait.FrameUV(1).yMin, 1e-5f, "The second frame sits one frame lower.");
        Assert.GreaterOrEqual(portrait.FrameUV(1).yMin, 0f);
        Assert.LessOrEqual(portrait.FrameUV(0).yMax, 1f);
        Assert.GreaterOrEqual(portrait.FrameUV(0).yMin, 0.5f, "The first frame is the top one.");

        int seen = 0;
        for (int i = 0; i < 100 && !call.IsOver; i++)
        {
            Assert.AreEqual(StoryScript.PhoneCall[runner.Index].Text, runner.RawText);
            seen = Mathf.Max(seen, runner.Index + 1);
            call.Tick(0.02f, false, DialogueInput.Continue);
        }
        Assert.IsTrue(call.IsOver);
        Assert.AreEqual(StoryScript.PhoneCall.Length, seen, "Every line of the call is heard.");
        Assert.IsFalse(runner.IsActive);
        Assert.IsFalse(runner.NpcPortrait.IsValid);
    }

    [Test]
    public void EnterOrAClickAnswersAndEscapeHangsUpRingingOrTalking()
    {
        var byEnter = new OpeningPhoneCall(null);
        byEnter.Tick(0.1f, false, DialogueInput.Continue);
        Assert.AreEqual(OpeningPhoneCall.Phase.Talking, byEnter.CurrentPhase);
        Assert.AreEqual(OpeningPhoneCall.HangUpHint, byEnter.Runner.EscapeHint);
        byEnter.Tick(0.1f, false, Escape);
        Assert.IsTrue(byEnter.IsOver, "Esc hangs up mid-call.");
        Assert.IsFalse(byEnter.Runner.IsActive);

        var byClick = new OpeningPhoneCall(null);
        byClick.Tick(0.1f, false, new DialogueInput { Choose = -1, Click = true });
        Assert.AreEqual(OpeningPhoneCall.Phase.Talking, byClick.CurrentPhase);

        var ignored = new OpeningPhoneCall(null);
        ignored.Tick(0.1f, false, Escape);
        Assert.IsTrue(ignored.IsOver, "Esc while it rings hangs up too, so the opening can't get stuck.");
        ignored.Tick(0.1f, true, DialogueInput.None);
        Assert.IsTrue(ignored.IsOver, "A hung-up call can't be answered again.");
        Assert.IsFalse(ignored.Answer());
    }

    [Test]
    public void TheCallIsInADarkRoomThatFadesOffOnceItEnds()
    {
        Texture2D room = Resources.Load<Texture2D>(OpeningPhoneCall.RoomResource);
        Assert.IsNotNull(room, "Resources/Story/dark_room is there.");
        Assert.AreSame(room, OpeningPhoneCall.RoomTexture);
        Assert.AreEqual(FilterMode.Point, room.filterMode);

        var call = new OpeningPhoneCall(null);
        Assert.IsTrue(call.IsShowing);
        Assert.AreEqual(0f, call.RoomAlpha, 1e-4f, "It fades in from the title.");
        call.Tick(OpeningPhoneCall.RoomFadeIn, false, DialogueInput.None);
        Assert.AreEqual(1f, call.RoomAlpha, 1e-4f, "Then covers the screen while the phone rings.");
        call.Tick(0.1f, true, DialogueInput.None);
        Assert.AreEqual(1f, call.RoomAlpha, 1e-4f, "And while Ollie talks.");

        call.End();
        Assert.IsTrue(call.IsOver);
        Assert.IsTrue(call.IsShowing, "The room outlasts the call.");
        call.Tick(OpeningPhoneCall.RoomHold * 0.9f, false, DialogueInput.None);
        Assert.AreEqual(1f, call.RoomAlpha, 1e-4f, "It holds a moment.");
        call.Tick(OpeningPhoneCall.RoomFadeOut * 0.5f, false, DialogueInput.None);
        Assert.Greater(call.RoomAlpha, 0f);
        Assert.Less(call.RoomAlpha, 1f, "Then fades off onto the boat.");
        call.Tick(OpeningPhoneCall.RoomFadeOut, false, DialogueInput.None);
        Assert.AreEqual(0f, call.RoomAlpha, 1e-4f);
        Assert.IsFalse(call.IsShowing);

        var early = new OpeningPhoneCall(null);
        early.Tick(OpeningPhoneCall.RoomFadeIn * 0.25f, false, DialogueInput.None);
        float halfIn = early.RoomAlpha;
        early.End();
        Assert.AreEqual(halfIn, early.RoomAlpha, 1e-4f, "Hung up while it fades in, it never flashes darker.");
    }

    [Test]
    public void ThePhoneRingsInBurstsOfBothFramesThenRests()
    {
        Assert.AreEqual(0, OpeningPhoneCall.RingFrame(0f));
        Assert.AreEqual(1, OpeningPhoneCall.RingFrame(OpeningPhoneCall.RingFlip * 1.5f));
        Assert.AreEqual(0, OpeningPhoneCall.RingFrame(OpeningPhoneCall.RingFlip * 2.5f));
        float quiet = (OpeningPhoneCall.RingBurst + OpeningPhoneCall.RingCycle) * 0.5f;
        for (float t = quiet; t < OpeningPhoneCall.RingCycle; t += 0.01f)
            Assert.AreEqual(0, OpeningPhoneCall.RingFrame(t), "Quiet between bursts.");
        Assert.AreEqual(1, OpeningPhoneCall.RingFrame(OpeningPhoneCall.RingCycle + OpeningPhoneCall.RingFlip * 1.5f), "And rings again.");
    }

    [Test]
    public void TheAnswerPromptFollowsTheControlMode()
    {
        ControlMode before = ControlSettings.Mode;
        try
        {
            ControlSettings.Set(ControlMode.KeyboardOnly, false);
            Assert.AreEqual("[E]", OpeningPhoneCall.Keys);
            ControlSettings.Set(ControlMode.MouseAndKeyboard, false);
            Assert.AreEqual("[E] OR [CLICK]", OpeningPhoneCall.Keys);
        }
        finally
        {
            ControlSettings.Set(before, false);
        }
    }

    [Test]
    public void OtherConversationsKeepTheirOwnPortraitsAndEscapeHint()
    {
        var runner = new DialogueRunner();
        Assert.AreEqual("[ESC] LEAVE", runner.EscapeHint);
        runner.Play(Speaker.Ollie, OpeningPhoneCall.PhonePortrait(), StoryScript.PhoneCall);
        Assert.IsTrue(runner.NpcPortrait.IsValid);
        runner.Play(Speaker.Ollie, StoryScript.PhoneCall);
        Assert.IsFalse(runner.NpcPortrait.IsValid, "A conversation without the override shows the speaker's own portrait.");
        runner.Play(Speaker.Ollie, OpeningPhoneCall.PhonePortrait(), StoryScript.PhoneCall);
        runner.Stop();
        Assert.IsFalse(runner.NpcPortrait.IsValid);
    }
}
