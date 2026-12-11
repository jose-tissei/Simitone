using System.Collections.Generic;

namespace Simitone.Conversations
{
    // One thing the planner could have picked: what the rules gave it, what Laya gave it, and the total after misjudgment noise.
    public class ScoredOption
    {
        public string Key, Label;
        public double Rules;
        public double? Laya;
        public double Total;
        public bool Chosen;
    }

    public class Contribution
    {
        public string Label;
        public double Value;
    }

    // Why ParallelSocialPlanner.Plan decided what it did. Filled only when a trace is passed in (the conversation simulator);
    // filling it draws no random numbers, so the plan is the same with and without.
    public class PlanTrace
    {
        public SocialAssessment Assessment;
        public Temperament Temperament;
        public bool ForcedGentle;          // de-escalating: the tone was not chosen
        public List<ScoredOption> Interactions = new List<ScoredOption>();
        public List<ScoredOption> Subjects = new List<ScoredOption>();
        public List<ScoredOption> Tones = new List<ScoredOption>();
        public List<Contribution> Outcome = new List<Contribution>();
        public double Score;               // the sum of Outcome
        public string Scale;               // how Score turns into bad / okay / great
    }
}
