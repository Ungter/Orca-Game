using System;
using System.Collections.Generic;

// Every spoken line of the story (Game Script 3rd Draft, Ollie's), in one place. {NAME} becomes the name
// the player typed. Orca travels with the player the whole way (leading or following), so he
// speaks up in every conversation. The three guardians (Antelope, Iguana, Panther) can be met in
// any order: what each says depends on how many of the others the player has already heard from
// (each guardian's clue word is in the bag once their conversation is over), so those
// conversations are built when they start. Some stop on a choice (Branch).
public static class StoryScript
{
    public enum Guardian { Antelope, Iguana, Panther }

    // A conversation that may stop on a choice: Lead, then (with Options) the picked Answer, then Tail.
    public sealed class Branch
    {
        public DialogueLine[] Lead = new DialogueLine[0];
        public string[] Options;
        public DialogueLine[][] Answers;
        public DialogueLine[] Tail = new DialogueLine[0];

        public bool HasChoice => Options != null && Options.Length > 0;

        // Everything after the choice (or after Lead when there is none).
        public DialogueLine[] After(int choice)
        {
            DialogueLine[] answer = HasChoice && Answers != null && choice >= 0 && choice < Answers.Length
                ? Answers[choice] : new DialogueLine[0];
            return Concat(answer, Tail);
        }

        // Every line, as if the first option was picked.
        public DialogueLine[] AllLines => HasChoice ? Concat(Lead, After(0)) : Concat(Lead, Tail);

        // Plays it in runner as npc's conversation; afterChoice runs once the second half has
        // started (callers sync their phases there), done once it is over.
        public void Play(DialogueRunner runner, Speaker npc, Action done, Action afterChoice = null)
        {
            if (!HasChoice)
            {
                runner.Play(npc, Concat(Lead, Tail), done);
                return;
            }
            runner.Play(npc, Lead, null, Options, choice =>
            {
                runner.Play(npc, After(choice), done);
                afterChoice?.Invoke();
            });
        }
    }

    public const string AntelopeWords = "LOSS, AIR";
    public const string IguanaWord = "THING";
    // Panther's spell, as written in the air, and as it goes in the bag (letters only).
    public const string PantherSpell = "A DE GUI";
    public const string PantherWord = "ADEGUI";
    // The Orca statue's anagram of all four clues, and the riddle it spells.
    public const string Riddle = "A SAILORS NIGHT GUIDE";

    private static DialogueLine Player(string text) => DialogueLine.Say(Speaker.Player, text);
    private static DialogueLine Orca(string text) => DialogueLine.Say(Speaker.Orca, text);
    private static DialogueLine Antelope(string text) => DialogueLine.Say(Speaker.Antelope, text);
    private static DialogueLine Iguana(string text) => DialogueLine.Say(Speaker.Iguana, text);
    private static DialogueLine Panther(string text) => DialogueLine.Say(Speaker.Panther, text);
    private static DialogueLine Ollie(string text) => DialogueLine.Say(Speaker.Ollie, text);
    private static DialogueLine OllieOrb(string text) => DialogueLine.Say(Speaker.OllieWithOrb, text);

    public static DialogueLine[] Concat(DialogueLine[] a, DialogueLine[] b)
    {
        var all = new List<DialogueLine>(a ?? new DialogueLine[0]);
        if (b != null) all.AddRange(b);
        return all.ToArray();
    }

    public static string Name(Guardian guardian) => guardian.ToString();

    // The word in the bag that shows the player has heard this guardian out.
    public static string ClueOf(Guardian guardian) =>
        guardian == Guardian.Antelope ? "LOSS" : guardian == Guardian.Iguana ? IguanaWord : PantherWord;

    public static bool HasHeardFrom(Guardian guardian)
    {
        InventorySystem inventory = InventorySystem.instance;
        return inventory != null && inventory.HasRevealedWord(ClueOf(guardian));
    }

    // The other guardians the player has not heard from yet.
    public static List<Guardian> Remaining(Guardian current)
    {
        var left = new List<Guardian>();
        foreach (Guardian guardian in (Guardian[])Enum.GetValues(typeof(Guardian)))
            if (guardian != current && !HasHeardFrom(guardian)) left.Add(guardian);
        return left;
    }

    // Whether the player has heard from any guardian but this one.
    public static bool HasHeardFromAnother(Guardian current) => Remaining(current).Count < 2;

    // "Panther or Antelope (depending on who the player hasn't spoken to yet)".
    private static string Who(List<Guardian> left) => left.Count == 0 ? "the others" : Name(left[0]);
    private static DialogueLine CountLeft(List<Guardian> left) =>
        Player(left.Count == 0 ? "That was the last of them." : "One more left.");

    // 0. The opening: before the boat sets off, Ollie phones the player (his portrait is the
    // ringing phone). The boat only moves once the call is over.
    public static readonly DialogueLine[] PhoneCall =
    {
        Ollie("Alright, listen up. Name's Ollie."),
        Ollie("Word has been going around the archipelago that someone's killed the guardians."),
        Ollie("I don't know how true that is, which is why I'm sending you to find out. I'll meet you there a little later."),
        Ollie("I know it's a bit late to be heading out on open water, but REMEMBER."),
        Ollie("A lighthouse is a sailor's night guide. The lighthouse near the island should keep you on track."),
        Ollie("Investigate and find out what happened. Good luck."),
    };

    // Ollie by the Orca statue: there from the player's first talk with a second guardian until
    // they go to solve the anagram.
    public static readonly DialogueLine[] OllieAtStatue =
    {
        Ollie("Looks like we may end up with some fog later tonight. Hopefully I can get out of here before then."),
        Ollie("You came separately, so I'm sure you'll be fine. I wonder if I can see it coming in from that lighthouse..."),
    };

    // 1. Arrival at the dock. Orca's first line asks for the player's name; the last ends in
    // AcceptHelp's choice. Either way he comes along: YES and he leads, NO and he follows.
    public static readonly DialogueLine[] Arrival =
    {
        new DialogueLine(Speaker.Orca, "HALT! Who are you, and why have you arrived at Moore Isle, home of the protectors of this archipelago?", true),
        Player("{NAME}. I was sent to investigate the deaths of the four guardians."),
        Orca("Very well. I apologize, human. It seems that we were not strong enough to prevent this catastrophe from happening."),
        Orca("Unfortunately there is much to do, and little time to do it with. Would you like me to show you around?"),
    };
    public static readonly string[] AcceptHelp = { "YES", "NO" };
    public static readonly DialogueLine[] HelpAccepted = { Orca("Very well then. Follow me.") };
    public static readonly DialogueLine[] HelpDeclined = { Orca("Very well then. But I shall follow you.") };

    // 2. Antelope's two tasks: the dice he hid (by the fountain), then the game of twenty-one.
    public static readonly DialogueLine[] AntelopeMeeting =
    {
        Antelope("Who are you?"),
        Player("I am a detective trying to figure out what happened here."),
        Antelope("Don't. This isn't an issue you can handle."),
        Orca("Antelope."),
        Antelope("Fine, but I don't trust idiots. I shall give you two tasks, and if you complete them both, I shall speak with you."),
        Antelope("I've hidden a dice somewhere around this island. Find it and bring it back to me, then I will reveal the next task."),
    };

    public static readonly DialogueLine[] AntelopeWaiting =
    {
        Antelope("No dice, no next task. It is hidden somewhere around this island."),
    };

    public static readonly DialogueLine[] AntelopeDiceReturned =
    {
        Antelope("Well done. Now the real test begins. We're going to play a little game. I hope you can count, human."),
        Orca("His games can be confusing, but I'll be sure to help you. Just trust ME."),
    };

    public static readonly DialogueLine[] AntelopeRematch = { Antelope("Back again? Then sit. I hope you know how to count, human.") };
    public static readonly DialogueLine[] AntelopeBeatenAgain = { Antelope("Again? Very well, you win. You have already heard all I know.") };
    public const string BusyLine = "ANTELOPE: You look busy. Come back when you are done.";

    // Antelope's last line; once it is out in full, LOSS and AIR go in the bag.
    public const string AntelopeClueLine = "Yes, but be careful. There is a great sense of LOSS in the AIR tonight.";

    // After the player wins the game of twenty-one.
    public static Branch AntelopeBeaten()
    {
        List<Guardian> left = Remaining(Guardian.Antelope);
        var lead = new List<DialogueLine>
        {
            Antelope("What is your name, human?"),
            Player("{NAME}."),
            Antelope("Very well. I don't tolerate fools, and you have proven yourself not to be one. What do you wish to know?"),
            Player("Do you know why this could have happened?"),
            Antelope("A long time ago this archipelago was full of aberrations. Working together, we four stopped them. Then we decided to keep watch over the archipelago, using this island as our home and focal point."),
            Antelope("It appears that someone is trying to put us back into those chaotic times."),
        };
        if (left.Count == 2)
        {
            lead.Add(Player("Can you explain more?"));
            lead.Add(Antelope("No. I do not know all the details, but there was an orb involved."));
            return new Branch
            {
                Lead = lead.ToArray(),
                Options = new[] { "An orb?", "Where is it?" },
                Answers = new[]
                {
                    new[] { Antelope("Panther is the creator. You will have to speak to them to find out more.") },
                    new[] { Antelope("That's a question for Iguana to answer. They are the one who hid it.") },
                },
                Tail = new[]
                {
                    Player("Guess we need to go find the others."),
                    Orca("Indeed. Thank you for your help, Antelope."),
                    Antelope(AntelopeClueLine),
                },
            };
        }
        lead.Add(Player("Is there anything else you can tell us?"));
        lead.Add(Antelope(left.Count == 1
            ? "No, but if you speak with " + Who(left) + ", they should tell you the rest of what you need to know."
            : "No. But with what the others have told you, you should know all you need to by now."));
        lead.Add(CountLeft(left));
        lead.Add(Orca("Let us be off then. Thank you for your help, Antelope."));
        lead.Add(Antelope(AntelopeClueLine));
        return new Branch { Lead = lead.ToArray() };
    }

    // 3. Iguana at the alchemist's house: first the grimoire Panther hid for her, then the potion
    // hunt. What she says depends on whether the player has heard from another guardian when they
    // first meet (askedAboutOrb: the player asked her about the orb); keep that answer for the
    // rest of her requests, so they follow on from the meeting.
    private const string PotionsLost = "I set down some potions around the island to let them soak in some moonlight, but I don't remember where I put them.";

    public static DialogueLine[] IguanaMeeting => IguanaMeetingFor(HasHeardFromAnother(Guardian.Iguana));

    public static DialogueLine[] IguanaMeetingFor(bool askedAboutOrb)
    {
        var lines = new List<DialogueLine>
        {
            Orca("Iguana! My friend, it's good to see you."),
            Iguana("You too! It's terrible what happened to us. Who's the human with you?"),
            Player("I am a detective sent by the people of the archipelago. My name is {NAME}."),
            Iguana("Nice to meet you, {NAME}. What can I do for you?"),
        };
        if (askedAboutOrb)
        {
            lines.Add(Player("I was hoping that you could tell us about the orb."));
            lines.Add(Iguana("So you've spoken to the others. I don't mind helping you out, but I need you to help me first."));
        }
        else
        {
            lines.Add(Player("Do you know why this could've happened?"));
            lines.Add(Iguana("I have a rough idea, but I can't help you out for free. I need you to help me out first."));
        }
        return lines.ToArray();
    }

    // Straight after the meeting: the grimoire. It lies in the crevice of the mound the Orca statue
    // stands on, which is where GrimoireHint points (in Iguana's words, not the game's).
    private const string GrimoireHint = "Panther did let slip once that it's tucked away somewhere around the Orca statue. Try looking around the mound it stands on.";
    public static readonly DialogueLine[] GrimoireRequest =
    {
        Iguana("Panther wrote me a grimoire full of ingredients that I can use for brewing potions. But instead of just giving it to me normally, they hid it somewhere around the island."),
        Iguana(GrimoireHint),
        Iguana("Can you help me find it?"),
        Player("Sure!"),
    };
    public static readonly DialogueLine[] GrimoireStillMissing = { Iguana("No luck with the grimoire yet? " + GrimoireHint) };

    // Then the potions (also straight after the meeting when there is no grimoire to find).
    public static DialogueLine[] PotionsRequest(bool askedAboutOrb) => askedAboutOrb
        ? new[]
        {
            Iguana("I have one more thing to ask of you. " + PotionsLost + " If you can find them and bring them back here for me, I'll tell you more about the orb."),
            Player("No problem, we'll be back soon."),
        }
        : new[]
        {
            Iguana("I need help with one more thing, then I'll tell you something useful. " + PotionsLost + " If you can find them and bring them back to me, I'll make sure all your hard work is returned in kind."),
            Player("Alright, we'll be back."),
        };

    public static DialogueLine[] GrimoireReturned(bool askedAboutOrb) => Concat(new[]
    {
        Player("Here's your grimoire."),
        Iguana(askedAboutOrb ? "Thank you so much for your help!" : "Thank you, {NAME}!"),
    }, PotionsRequest(askedAboutOrb));

    // The hunt's instructions, as she hands the letter over.
    public static readonly DialogueLine[] LetterGiven =
    {
        Iguana("Here, take this letter. Its map of the island will help you find them."),
        Iguana("Hold the letter up with its number, then press E to start the hunt. Every border you cross costs a step, so plan your route!"),
    };
    public static readonly DialogueLine[] LetterNoRoom = { Iguana("I have a letter for you, but your bag is full! Come back for it.") };
    public static readonly DialogueLine[] KeepLooking = { Iguana("My potions are still out there somewhere. Keep looking!") };

    // Her last line; THING is written on the letter after it.
    public const string IguanaClueLine = "Of course! If you keep looking around, I'm sure you'll find the THING you're after.";

    // Bringing the potions back. The clue is written on the letter afterwards.
    public static Branch PotionsFound()
    {
        List<Guardian> left = Remaining(Guardian.Iguana);
        if (left.Count == 2)
        {
            return new Branch
            {
                Lead = new[]
                {
                    Player("Here are your potions."),
                    Iguana("Thanks! You're a life saver. A long time ago I hid something very important around this island. I checked where I put it after I died, and it's not there anymore."),
                    Player("Where did you hide it?"),
                    Iguana("I'm sorry, I can't tell you that because of an oath. But someone took it. Do you want to know more about what it was, or about when I hid it?"),
                },
                Options = new[] { "When.", "What." },
                Answers = new[]
                {
                    new[] { Iguana("Then go find Antelope. They remember those times better than the rest of us.") },
                    new[] { Iguana("Then go find Panther. They're an eccentric one, but a true scholar nonetheless.") },
                },
                Tail = new[]
                {
                    Player("Guess we need to go find the others."),
                    Orca("Correct. Thank you for your help, Iguana."),
                    Iguana(IguanaClueLine),
                },
            };
        }
        return new Branch
        {
            Lead = new[]
            {
                Player("Here are your potions."),
                Iguana("Thanks! You're a life saver. A long time ago I hid something very important around this island."),
                Player("The orb?"),
                Iguana("Correct! But I can't talk too much about it because of an oath. I checked where I put it after I died, and it's no longer there."),
                Player("Someone took it."),
                Iguana(left.Count == 1
                    ? "Exactly. I have other tasks to do, so I can't help you, but " + Who(left) + " can tell you the rest of what you need to know. Good luck!"
                    : "Exactly. I have other tasks to do, so I can't help you any further, but with what the others told you, you should have all you need. Good luck!"),
                CountLeft(left),
                Orca("Let us be off then. Thank you for your help, Iguana."),
                Iguana(IguanaClueLine),
            },
        };
    }

    // After THING is written on the letter.
    public static readonly DialogueLine[] ClueRead = { Orca("\"THING\"... Let us keep that word in mind, {NAME}.") };
    public static readonly DialogueLine[] IguanaFarewell = { Iguana("Good luck, {NAME}! I'm sure you'll find the THING you're after.") };

    // 4. Panther at the magician's house: his wand in the forest behind it (his grave, on the way,
    // points to the spot), the hat trick.
    public static readonly DialogueLine[] PantherMeeting =
    {
        Panther("Hello, Orca. Human."),
        Player("I am..."),
        Panther("Shush! Bring me my wand and let me show you the wonders of magic!"),
        Player("Where's your wand?"),
        Panther("Check the forest behind this building. You'll know when you find it."),
        Panther("My grave lies back there too. Read what is carved on it on your way; it remembers that night better than I do."),
    };
    public static readonly DialogueLine[] PantherWaiting =
    {
        Panther("No wand, no magic. Check the forest behind this building, and read my gravestone on the way."),
    };
    public const string PantherBusyLine = "PANTHER: I can see you are busy. Come back later, when you are done!";

    // Each ends in the Ready choice.
    public static readonly DialogueLine[] WandReturned =
    {
        Panther("Excellent! Let us begin! Are you ready?"),
    };
    public static readonly DialogueLine[] TrickOffer = { Panther("Back for more wonders of magic? Are you ready?") };
    public static readonly string[] Ready = { "YES", "NO" };
    public static readonly DialogueLine[] NotReady = { Panther("Come back whenever you're ready.") };

    // His last line; the wand writes the spell in the air after it.
    public const string PantherClueLine = "A spell before you go: A DE GUI. I'm sure it'll help you really soon.";

    // Back in the room after the hat trick is won.
    public static Branch TrickWon()
    {
        List<Guardian> left = Remaining(Guardian.Panther);
        var lead = new List<DialogueLine>
        {
            Panther("Well done, {NAME}!"),
            Player("How do you know my name?"),
            Panther("I just showed you one of the wonders of magic, and this is how you respond? Antelope won't like that. Anywho, what do you wish to know?"),
        };
        if (left.Count == 2)
        {
            lead.Add(Player("Do you know why this could've happened?"));
            lead.Add(Panther("This island is full of magic. That's why us guardians are able to remain here as spirits."));
            lead.Add(Panther("The archipelago used to run rampant with magic, but that changed after I created an orb by condensing scattered mana."));
            return new Branch
            {
                Lead = lead.ToArray(),
                Options = new[] { "Where's the orb?", "When did you make the orb?" },
                Answers = new[]
                {
                    new[] { Panther("You'll have to talk to Iguana. It was their job to hide it.") },
                    new[] { Panther("That's a question for Antelope. They remember the past better than anyone else.") },
                },
                Tail = new[]
                {
                    Player("Guess we need to go find the others."),
                    Orca("Agreed. Thank you for your help, Panther."),
                    Panther(PantherClueLine),
                },
            };
        }
        lead.Add(Panther("This island is full of magic. That's why us guardians are able to remain here as spirits."));
        lead.Add(Panther("The archipelago used to run rampant with magic, but that changed after I created an orb by condensing scattered mana."));
        lead.Add(Player("I see."));
        lead.Add(Panther(left.Count == 1
            ? "Unfortunately I don't know where it is, nor do I remember anything from that time, but " + Who(left) + " should be able to tell you everything else you need to know."
            : "Unfortunately I don't know where it is, nor do I remember anything from that time. But it sounds like the others have told you the rest."));
        lead.Add(CountLeft(left));
        lead.Add(Orca("Let us be off then. Thank you for your help, Panther."));
        lead.Add(Panther(PantherClueLine));
        return new Branch { Lead = lead.ToArray() };
    }

    // After the wand has written the spell (and sketched the Orca statue) in the air.
    public static readonly DialogueLine[] SecretRevealed = { Orca("A DE GUI... and my statue beneath it. Let us keep that in mind.") };

    // Panther's gravestone, read aloud.
    public static readonly DialogueLine[] PantherGrave =
    {
        Player("\"Here lies Panther. Magician, scholar, guardian.\""),
        Player("There's more carved underneath: \"My last trick was played behind a tree, in the forest beside my house.\""),
        Orca("The forest next to his house! If his wand is anywhere, it's there."),
    };

    // 5. Every clue found: the Orca statue, its anagram and the riddle it spells.
    public static readonly DialogueLine[] AllHints =
    {
        Orca("Anything?"),
        Player("Almost. But I need to go to the statue first and think things through."),
    };

    // Only for a player Orca isn't travelling with when every clue is found.
    public static readonly DialogueLine[] StatueMeeting =
    {
        Orca("There you are, {NAME}. Anything?"),
        Player("Almost. I need to think things through at the statue."),
    };

    // The anagram is solved: first the riddle it leads to comes up on a card (RiddlePoem, with
    // RiddleHint under it), then RiddleRead, ending in RiddleChoices.
    public static readonly string[] RiddlePoem =
    {
        "In the dark I shine,",
        "Land is what I help sailors find.",
        "I stand up tall with a vast view,",
        "And put you back on the path you once knew.",
        "What am I?",
    };
    public const string RiddleHint = "Hint: think back to the start of the game.";

    public static readonly DialogueLine[] RiddleRead =
    {
        Player("A sailor's night guide....."),
        Orca("A riddle?"),
    };
    public static readonly string[] RiddleChoices = { "I understand. Follow me.", "I don't know." };
    public static readonly DialogueLine[] RiddleSolved = { };
    public static readonly DialogueLine[] RiddleHelped =
    {
        Orca("A sailor's night guide.....like a lighthouse?"),
        Player("Of course! Let's go."),
    };
    // Both ways end here: the lighthouse is on its own island, so back to the boat at the dock.
    public static readonly DialogueLine[] BackToTheDock =
    {
        Orca("The lighthouse stands on its own island across the water. Back to the dock, {NAME}: the boat is the only way there."),
    };

    // 6. Landing on the lighthouse island: Ollie, who sent the player, waits there with the orb.
    // The conversation stops after OllieVanishLine: the orb rises over his head, shakes and he is
    // gone in a blue blast; then LighthouseAfterVanish, and Orca leaves to gather the guardians.
    public const string OllieVanishLine = "I didn't think the guards would come back as spirits, so I needed a distraction. Thanks for that, kid. No hard feelings, yeah?";
    public static readonly DialogueLine[] LighthouseConfrontation =
    {
        Orca("HALT!"),
        OllieOrb("Is there a problem, dear guardian?"),
        Player("Ollie? What are you doing with that orb?"),
        OllieOrb("The new wind that will blow through this archipelago. There are untapped profits to be made with these islands."),
        Orca("FOOL! {NAME}, we have to stop him. Go after him while I gather the rest of the guardians. We cannot let him escape."),
        Player("But why? You were the one who called me here. Why do this?"),
        OllieOrb(OllieVanishLine),
    };
    public static readonly DialogueLine[] LighthouseAfterVanish =
    {
        Orca("{NAME!}!"),
        Player("I'm on it."),
    };
}
