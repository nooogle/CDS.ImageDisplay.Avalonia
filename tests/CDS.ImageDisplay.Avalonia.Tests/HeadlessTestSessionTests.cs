using AwesomeAssertions;

namespace CDS.ImageDisplay.Tests;

/// <summary>
/// Tests for <see cref="HeadlessTestSession"/>.
/// </summary>
[TestClass]
public sealed class HeadlessTestSessionTests
{
    [TestMethod]
    public async Task RunAsync_BodyThrowsAfterAwait_Propagates()
    {
        Func<Task> act = () => HeadlessTestSession.RunAsync(async () => { await Task.Yield(); throw new InvalidOperationException("seen"); });
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("seen");
    }
}
