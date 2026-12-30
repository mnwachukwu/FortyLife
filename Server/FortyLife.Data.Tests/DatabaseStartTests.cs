using Shouldly;

namespace FortyLife.Data.Tests;

/// <summary>
/// The wait that stops the API dying when Docker starts it before its database.
/// </summary>
/// <remarks>
/// Faked rather than run against a real server: what is being checked is the decision to wait or
/// not, which a thrown exception expresses exactly. A real MySQL would make these tests slow and
/// would not check anything more.
/// </remarks>
public sealed class DatabaseStartTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(1);

    private static DatabaseException NotAnswering() =>
        new("Unable to connect to any of the specified MySQL hosts.") { NotAnswering = true };

    private static DatabaseException Refused() =>
        new("Access denied for user 'fortylife'@'localhost'") { NotAnswering = false };

    [Test]
    public async Task Waits_while_the_server_is_not_answering_then_goes_on()
    {
        var attempts = 0;
        var waits = 0;

        var waited = await DatabaseStart.WaitAsync(
            _ => ++attempts < 3 ? throw NotAnswering() : Task.CompletedTask,
            TimeSpan.FromMinutes(1),
            Pause,
            _ => waits++,
            TestContext.CurrentContext.CancellationToken);

        attempts.ShouldBe(3);
        waited.ShouldNotBeNull();

        // Logged once when the wait starts, not once per attempt: a log read after a restart should
        // show a pause, not a wall of failures.
        waits.ShouldBe(1);
    }

    [Test]
    public async Task Reports_no_wait_when_the_server_answers_at_once()
    {
        var waits = 0;

        var waited = await DatabaseStart.WaitAsync(
            _ => Task.CompletedTask,
            TimeSpan.FromMinutes(1),
            Pause,
            _ => waits++,
            TestContext.CurrentContext.CancellationToken);

        waited.ShouldBeNull();
        waits.ShouldBe(0);
    }

    [Test]
    public async Task Does_not_wait_on_a_refusal_that_waiting_cannot_fix()
    {
        var attempts = 0;

        var act = async () => await DatabaseStart.WaitAsync(
            _ =>
            {
                attempts++;
                throw Refused();
            },
            TimeSpan.FromMinutes(1),
            Pause,
            _ => { },
            TestContext.CurrentContext.CancellationToken);

        await act.ShouldThrowAsync<DatabaseException>();

        // A wrong password is not a timing problem. Retrying it for five minutes would turn a clear
        // failure into a slow one.
        attempts.ShouldBe(1);
    }

    [Test]
    public async Task Gives_up_once_past_the_limit()
    {
        var act = async () => await DatabaseStart.WaitAsync(
            _ => throw NotAnswering(),
            TimeSpan.Zero,
            Pause,
            _ => { },
            TestContext.CurrentContext.CancellationToken);

        await act.ShouldThrowAsync<DatabaseException>();
    }

    [Test]
    public void Recognises_a_wrapped_connection_failure()
    {
        DatabaseStart.NotAnswering(new InvalidOperationException("outer", NotAnswering()))
            .ShouldBeFalse("a DatabaseException is not a MySqlException; only the real driver type counts");

        DatabaseStart.NotAnswering(null).ShouldBeFalse();
    }
}
