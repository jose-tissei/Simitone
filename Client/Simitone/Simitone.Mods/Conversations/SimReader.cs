using System.Collections.Generic;
using FSO.Content;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Conversations;

namespace Simitone.Mods.Conversations
{
    /// <summary>What the conversation rules need to know about a Sim, read from the game.</summary>
    internal static class SimReader
    {
        public static RawSim Read(VMAvatar sim, VMAvatar other, VM vm)
        {
            short Data(VMPersonDataVariable v) => sim.GetPersonData(v);
            var raw = new RawSim
            {
                Name = sim.Name,
                NeighborId = Data(VMPersonDataVariable.NeighborId),
                Nice = Data(VMPersonDataVariable.NicePersonality),
                Active = Data(VMPersonDataVariable.ActivePersonality),
                Generous = Data(VMPersonDataVariable.GenerousPersonality),
                Playful = Data(VMPersonDataVariable.PlayfulPersonality),
                Outgoing = Data(VMPersonDataVariable.OutgoingPersonality),
                Neat = Data(VMPersonDataVariable.NeatPersonality),
                Cooking = Data(VMPersonDataVariable.CookingSkill),
                Charisma = Data(VMPersonDataVariable.CharismaSkill),
                Mechanical = Data(VMPersonDataVariable.MechanicalSkill),
                Creativity = Data(VMPersonDataVariable.CreativitySkill),
                Body = Data(VMPersonDataVariable.BodySkill),
                Logic = Data(VMPersonDataVariable.LogicSkill),
                Age = Data(VMPersonDataVariable.PersonsAge),
                Female = Data(VMPersonDataVariable.Gender) != 0,
                Mood = sim.GetMotiveData(VMMotive.Mood),
                Social = sim.GetMotiveData(VMMotive.Social),
            };
            if (other != null)
            {
                Relationship(vm, sim, other, out raw.StrToTarget, out raw.LtrToTarget);
                Relationship(vm, other, sim, out raw.TargetStrToMe, out raw.TargetLtrToMe);
            }
            for (var i = 0; i < 8; i++) raw.Interests[i] = Data((VMPersonDataVariable)((int)VMPersonDataVariable.Interest_TravelToys + i));
            raw.Interests = TopicLogic.Normalize(raw.Interests);

            var jobType = Data(VMPersonDataVariable.JobType);
            var level = Data(VMPersonDataVariable.JobPromotionLevel);
            var job = jobType > 0 ? Content.Get().Jobs?.GetJob((ushort)jobType) : null;
            if (job != null)
            {
                raw.Career = job.Name ?? "";
                if (job.JobLevels != null && level >= 0 && level < job.JobLevels.Length) raw.JobTitle = job.JobLevels[level].JobName ?? "";
            }
            return raw;
        }

        // short term and long term, from the neighbourhood (TS1) or what the lot knows
        private static void Relationship(VM vm, VMAvatar from, VMAvatar to, out short shortTerm, out short longTerm)
        {
            shortTerm = 0;
            longTerm = 0;
            List<short> values = null;
            if (vm.TS1)
            {
                var neighbor = Content.Get().Neighborhood?.GetNeighborByID(from.GetPersonData(VMPersonDataVariable.NeighborId));
                neighbor?.Relationships?.TryGetValue(to.GetPersonData(VMPersonDataVariable.NeighborId), out values);
            }
            if (values == null) from.MeToObject?.TryGetValue((ushort)to.ObjectID, out values);
            if (values == null) return;
            if (values.Count > 0) shortTerm = values[0];
            if (values.Count > 2) longTerm = values[2];
        }
    }
}
