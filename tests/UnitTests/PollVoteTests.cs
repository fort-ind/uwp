using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;

namespace Fort.ind_UWP.Tests
{
    [TestClass]
    public sealed class PollVoteTests
    {
        private static SocialPoll Poll()
        {
            return SocialPoll.FromJson(JObject.Parse(
                "{\"multiple\":true,\"choices\":[{\"text\":\"a\",\"votes\":3,\"isVoted\":false},{\"text\":\"b\",\"votes\":0,\"isVoted\":true}]}"));
        }

        [TestMethod]
        public void UndoingAVoteRestoresThePoll()
        {
            var undone = Poll().WithVote(0, true).WithoutMyVote(0);

            CollectionAssert.AreEqual(new[] { 3, 0 }, undone.Choices.Select(choice => choice.Votes).ToArray());
            CollectionAssert.AreEqual(new[] { false, true }, undone.Choices.Select(choice => choice.IsVoted).ToArray());
            Assert.IsTrue(undone.Multiple);
        }

        [TestMethod]
        public void UndoingAVoteThatIsNotThereChangesNothing()
        {
            var poll = Poll();

            Assert.AreSame(poll, poll.WithoutMyVote(0));
            Assert.AreSame(poll, poll.WithoutMyVote(-1));
            Assert.AreSame(poll, poll.WithoutMyVote(2));
        }

        [TestMethod]
        public void VotesNeverGoBelowZero()
        {
            Assert.AreEqual(0, Poll().WithoutMyVote(1).Choices[1].Votes);
        }
    }
}
