namespace RoomRacer
{
    /// <summary>
    /// The story as it comes with the kit. It is copied into Settings/Story.asset once. After that you change the
    /// story there, in the Inspector. Each line has a sound file with the same name in the Voice folder.
    /// </summary>
    static class StoryText
    {
        const Speaker Mira = Speaker.Mira;
        const Speaker Echo = Speaker.Echo;

        public static Line[] Lines() => new[]
        {
            // The first time the game starts.
            new Line("open1", Mira, "Hello? Is anyone out there?"),
            new Line("open2", Mira, "Okay, Mira. Do not panic. Everything is just... really, really big."),
            new Line("open3", Mira, "Wait. That is not a mountain. That is a person! Hello up there!"),
            new Line("open4", Mira, "I'm Mira. I test cars. My new engine was supposed to make me faster. It made me smaller."),
            new Line("open5", Mira, "I think speed can take me home again. But I need a road, and you are the one with the big hands."),

            // Drawing the road.
            new Line("draw1", Mira, "Point at the floor and pull the trigger. Every click is a piece of my road."),
            new Line("draw2", Mira, "Now bring it back to the first ball, so I can drive in circles."),
            new Line("draw3", Mira, "Red means I can't drive there. Can you move a ball?"),
            new Line("draw4", Mira, "Look at that. A real road! You are good at this."),

            // In your hand, before the race.
            new Line("hold1", Mira, "Can you put me on the start line? Pick me up. Gently, please."),
            new Line("hold2", Mira, "Whoa! That is high. That is really high."),
            new Line("hold3", Mira, "Giant! I'm upside down!"),
            new Line("hold4", Mira, "Please don't shake the car. I get car sick."),
            new Line("hold5", Mira, "Wow. You have very big eyes."),
            new Line("hold6", Mira, "Perfect parking. Thank you, giant."),

            // Chapter 1: Hello, Giant
            new Line("one1", Mira, "Let's see what she can do. Right trigger is go. Left stick is steer."),
            new Line("one2", Mira, "Ha! Your floor goes on forever!"),
            new Line("one3", Mira, "The engine is waking up! Every lap gives it a little more power."),

            // Chapter 2: Loose Sparks
            new Line("two1", Mira, "Uh oh. My engine is leaking sparks. They are all over your road."),
            new Line("two2", Mira, "Catch them before the battery is empty. And each spark gives me boost. Press A to use it."),
            new Line("two3", Mira, "That's half of them. Keep going!"),
            new Line("two4", Mira, "Every single one! Oh, I can feel that."),
            new Line("two5", Mira, "And the battery is empty. It's fine. Put me back, and we try again."),

            // Chapter 3: Echo
            new Line("three1", Mira, "Hold on. Something came through after me."),
            new Line("three2", Echo, "Something came through after me."),
            new Line("three3", Mira, "That's my voice. And that's my car! It copies everything I do."),
            new Line("three4", Mira, "If it gets home before me, there is no way back. So we win. Simple."),
            new Line("three5", Mira, "Ha! Try to copy that!"),
            new Line("three6", Mira, "It's fast. Of course it's fast, it's me. One more time."),

            // Chapter 4: Lights Out
            new Line("four1", Mira, "Hey! Who turned off the sun?"),
            new Line("four2", Echo, "Who turned off the sun?"),
            new Line("four3", Mira, "Echo did. It eats light. Good thing I have headlights."),
            new Line("four4", Mira, "Follow the gates. Every gate gives us a few more seconds."),
            new Line("four5", Mira, "We made it. And look! I know that light. That's the way home."),
            new Line("four6", Mira, "Too dark, too slow. Shake it off. Again."),

            // Chapter 5: The Way Home
            new Line("five1", Mira, "This is it, giant. When I win this race, the portal opens."),
            new Line("five2", Echo, "When I win this race, the portal opens."),
            new Line("five3", Mira, "Not today, Echo."),
            new Line("five4", Mira, "The portal is open! Drive me through it! Full speed!"),
            new Line("five5", Mira, "No, no, no. The light is still there. We can still do this."),

            // The end.
            new Line("end1", Mira, "Hello? Giant? Can you hear me?"),
            new Line("end2", Mira, "I'm home. Everything has the right size again. My coffee is still warm!"),
            new Line("end3", Mira, "I sent you something. It's only a toy. But it's fast, and now it's yours."),
            new Line("end4", Mira, "Thank you for the roads."),

            // While driving.
            new Line("low", Mira, "Battery is low. Hurry!"),
            new Line("last", Mira, "Last lap! Everything you've got!"),
            new Line("behind", Mira, "It's ahead of us! Boost!"),
            new Line("ahead", Mira, "Bye bye, copy cat!"),
            new Line("back1", Mira, "Okay, back on the road."),
            new Line("back2", Mira, "That was not the road."),
            new Line("back3", Mira, "I meant to do that."),
            new Line("jump", Mira, "Yes! We are flying!"),
            new Line("record", Mira, "New record!"),
            new Line("idle", Mira, "Any time you're ready, giant."),
            new Line("free", Mira, "No race, no rush. Just you, me and the road."),
        };

        public static Chapter[] Chapters() => new[]
        {
            new Chapter
            {
                title = "Hello, Giant", goal = Goal.Laps, metres = 16f, task = "Drive {0} laps",
                before = new[] { "one1" }, halfway = "one2", won = new[] { "one3" },
            },
            new Chapter
            {
                title = "Loose Sparks", goal = Goal.Sparks, metres = 30f, task = "Catch {0} sparks before the battery is empty",
                before = new[] { "two1", "two2" }, halfway = "two3", won = new[] { "two4" }, lost = new[] { "two5" },
            },
            new Chapter
            {
                title = "Echo", goal = Goal.Race, metres = 40f, rivalSpeed = 0.72f, task = "{0} laps. Be faster than Echo",
                before = new[] { "three1", "three2", "three3", "three4" }, won = new[] { "three5" }, lost = new[] { "three6" },
            },
            new Chapter
            {
                title = "Lights Out", goal = Goal.Gates, metres = 45f, night = true, task = "{0} gates. Each one gives you time",
                before = new[] { "four1", "four2", "four3", "four4" }, won = new[] { "four5" }, lost = new[] { "four6" },
            },
            new Chapter
            {
                title = "The Way Home", goal = Goal.Race, metres = 55f, night = true, rivalSpeed = 0.82f, portal = true, task = "{0} laps. Beat Echo to open the portal",
                before = new[] { "five1", "five2", "five3" }, won = new[] { "five4" }, lost = new[] { "five5" },
            },
        };
    }
}
