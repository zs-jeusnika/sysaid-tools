using SysAid.Mcp.Contracts;
using SysAid.Mcp.Contracts.Results;
using SysAid.Mcp.Infrastructure.WebUi;

namespace SysAid.Mcp.IntegrationTests.Fakes;

/// <summary>
/// Stands in for the browser: silent sign-ins answer from a queue (the last one repeats), interactive ones complete when the test says so.
/// </summary>
public sealed class FakeWebUiSessionProvider : IWebUiSessionProvider
{
    private readonly Queue<Func<Task<Result<WebUiSession>>>> _silent = new();
    private int _silentCalls;
    private int _interactiveCalls;

    public FakeWebUiSessionProvider(string cookie) => SilentlyReturn(cookie);

    public bool IsFirstUse { get; set; }

    public int SilentCalls => _silentCalls;

    public int InteractiveCalls => _interactiveCalls;

    public TaskCompletionSource<Result<WebUiSession>> Interactive { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public static Result<WebUiSession> SignInRequired() => Result.Failure<WebUiSession>(ErrorResponseCodes.SignInRequired, "SysAid needs an interactive sign-in.");

    public FakeWebUiSessionProvider SilentlyReturn(string cookie) => SilentlyReturn(Result.Success(new WebUiSession(cookie)));

    public FakeWebUiSessionProvider SilentlyReturn(Result<WebUiSession> result) => SilentlyReturn(() => Task.FromResult(result));

    public FakeWebUiSessionProvider SilentlyReturn(Func<Task<Result<WebUiSession>>> signIn)
    {
        _silent.Enqueue(signIn);
        return this;
    }

    /// <summary>Forgets the queued silent answers, e.g. to replace the default one.</summary>
    public FakeWebUiSessionProvider ClearSilent()
    {
        _silent.Clear();
        return this;
    }

    public Task<Result<WebUiSession>> SignInSilentlyAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _silentCalls);
        return (_silent.Count > 1 ? _silent.Dequeue() : _silent.Peek())();
    }

    public Task<Result<WebUiSession>> SignInInteractivelyAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _interactiveCalls);
        return Interactive.Task;
    }

    /// <summary>Lets the next interactive sign-in wait for a fresh completion source.</summary>
    public void ResetInteractive() => Interactive = new TaskCompletionSource<Result<WebUiSession>>(TaskCreationOptions.RunContinuationsAsynchronously);
}
