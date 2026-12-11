using System;
using Simitone.Conversations;

namespace ConversationSim
{
    // What should never happen. "Run 1,000" counts how often each one does; add your own here (the app rebuilds on save).
    public static class Rules
    {
        public class Rule
        {
            public string Name;
            public Func<RawSim, RawSim, ParallelSocialPlan, bool> Broken;   // speaker, listener, what was planned
        }

        public static readonly Rule[] All =
        {
            new Rule { Name = "No flirting with someone in a bad mood", Broken = (a, b, p) => p.Interaction == "flirt" && b.Mood < -30 },
            new Rule { Name = "No teasing or bragging at someone in a bad mood", Broken = (a, b, p) => (p.Interaction == "tease" || p.Interaction == "brag") && b.Mood < -30 },
            new Rule { Name = "No bold tone with someone in a bad mood", Broken = (a, b, p) => p.Tone == Tone.Bold && b.Mood < -30 },
            new Rule { Name = "No flirting below daily 35 and lifetime 20", Broken = (a, b, p) => p.Interaction == "flirt" && (a.StrToTarget < 35 || a.LtrToTarget < 20) },
        };
    }
}
