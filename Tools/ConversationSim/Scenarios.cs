namespace ConversationSim
{
    // Starting points; "Save" adds your own to the scenarios folder.
    public static class Scenarios
    {
        private static SimSpec Bob(short mood = 20, short str = 42, short ltr = 25) => new SimSpec
        {
            Name = "Bob", Nice = 600, Playful = 700, Outgoing = 500, Charisma = 200, Cooking = 100, Logic = 300, Mood = mood, Str = str, Ltr = ltr,
            Interests = new short[] { 300, 500, 400, 300, 800, 700, 400, 500 },
        };

        private static SimSpec Betty(short mood = -45, short str = 38, short ltr = 22) => new SimSpec
        {
            Name = "Betty", Nice = 700, Playful = 400, Outgoing = 600, Charisma = 400, Cooking = 700, Logic = 100, Mood = mood, Str = str, Ltr = ltr,
            Interests = new short[] { 500, 100, 300, 500, 900, 200, 700, 800 },
        };

        public static Scenario[] All() => new[]
        {
            new Scenario { Name = "Bad day at home", Speaker = Bob(), Listener = Betty() },
            new Scenario { Name = "Strangers meet", Speaker = Bob(20, 0, 0), Listener = Betty(10, 0, 0) },
            new Scenario { Name = "After an argument", Speaker = Bob(-10, 5, 25), Listener = Betty(-20, -5, 22), BadHistory = 2 },
            new Scenario { Name = "News to tell", Speaker = Bob(40, 50, 30), Listener = Betty(30, 50, 30), News = true },
            new Scenario { Name = "Sweethearts", Speaker = Bob(60, 80, 70), Listener = Betty(60, 80, 70) },
        };
    }
}
