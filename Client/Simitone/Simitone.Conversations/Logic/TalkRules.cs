using System;

namespace Simitone.Conversations
{
    // How a topic the player (or the game's own Talk) picked turns out, and the tone a Sim uses when nobody chooses one.
    public static class TalkRules
    {
        // 1 = bad, 2 = ok, 3 = great: the listener's interest, one step up when both are good at what the topic is about
        public static int Quality(RawSim speaker, RawSim listener, AiSubject subject)
        {
            var quality = TopicLogic.OutcomeFor(listener.Interests[subject.Interest]);
            if (subject.Skill != SkillKind.None && listener.SkillValue(subject.Skill) >= 400 && speaker.SkillValue(subject.Skill) >= 300)
                quality = Math.Min(3, quality + 1);
            return quality;
        }

        public static Tone OwnTone(RawSim speaker, AiSubject subject)
        {
            return speaker.Playful > 650 ? Tone.Playful : speaker.Outgoing > 650 && speaker.Nice < 400 ? Tone.Bold : subject.ToneHint;
        }
    }
}
