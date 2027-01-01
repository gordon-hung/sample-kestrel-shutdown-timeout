using SampleKestrelShutdownTimeout.WebApp;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SampleKestrelShutdownTimeout.WebAppTests;

/// <summary>
/// Checks when the services enter their shutdown work. The 35 and 45 second waits themselves are not awaited.
/// </summary>
public sealed class BackgroundServiceTests
{
	private readonly RecordingLogger<TimeBackgroundService> _logger = new();
	private readonly GlobalSettings _settings = new();

	private BackgroundService Create(int seconds)
		=> seconds == 35
			? new TimeBackgroundService(_logger, TimeProvider.System, _settings)
			: new TimeOutBackgroundService(_logger, TimeProvider.System, _settings);

	[Theory]
	[InlineData(35)]
	[InlineData(45)]
	public async Task Shutdown_Work_Starts_After_Shutdown_Is_Flagged(int seconds)
	{
		using var sut = Create(seconds);
		await sut.StartAsync(CancellationToken.None);
		await WaitForLogAsync("Count:1 ");
		Assert.DoesNotContain(_logger.Entries, x => x.Message.Contains("Begin at"));

		_settings.ShutdownTimeout = true;

		await WaitForLogAsync($"Begin at {seconds} seconds");
		Assert.False(sut.ExecuteTask!.IsCompleted);
	}

	[Theory]
	[InlineData(35)]
	[InlineData(45)]
	public async Task Cancellation_Is_Logged_And_Does_Not_Skip_Shutdown_Work(int seconds)
	{
		using var stopping = new CancellationTokenSource();
		using var sut = Create(seconds);
		await sut.StartAsync(stopping.Token);
		await WaitForLogAsync("Count:1 ");

		_settings.ShutdownTimeout = true;
		using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
		await sut.StopAsync(timeout.Token);

		await WaitForLogAsync($"Begin at {seconds} seconds");
		Assert.Contains(_logger.Entries, x => x.Level == LogLevel.Error);
		Assert.False(sut.ExecuteTask!.IsCompleted);
	}

	[Fact]
	public async Task Shutdown_Work_Runs_To_The_End()
	{
		using var sut = new ShortShutdownTask(_logger, TimeProvider.System, _settings);
		_settings.ShutdownTimeout = true;

		await sut.StartAsync(CancellationToken.None);
		await sut.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(20));

		Assert.Collection(
			_logger.Entries,
			x => Assert.Contains("Begin at 0 seconds", x.Message),
			x => Assert.Contains("Finish at 0 seconds", x.Message));
	}

	[Fact]
	public async Task Unexpected_Error_Is_Logged_And_Counting_Continues()
	{
		using var sut = new ShortShutdownTask(_logger, new FailingOnceTimeProvider(), _settings);

		await sut.StartAsync(CancellationToken.None);
		await WaitForLogAsync("Count:2 Message:This is being executed");
		_settings.ShutdownTimeout = true;
		await sut.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(20));

		var error = Assert.Single(_logger.Entries, x => x.Level == LogLevel.Error);
		Assert.Contains("Count:1 Message:No clock", error.Message);
	}

	/// <summary>
	/// The same work as the real services without the long wait.
	/// </summary>
	private sealed class ShortShutdownTask(ILogger logger, TimeProvider timeProvider, GlobalSettings globalSettings)
		: ShutdownTaskBackgroundService(logger, timeProvider, globalSettings, seconds: 0);

	private sealed class FailingOnceTimeProvider : TimeProvider
	{
		private int _calls;

		public override DateTimeOffset GetUtcNow()
			=> Interlocked.Increment(ref _calls) == 1 ? throw new InvalidOperationException("No clock") : base.GetUtcNow();
	}

	private async Task WaitForLogAsync(string text)
	{
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
		while (!_logger.Entries.Any(x => x.Message.Contains(text)))
		{
			await Task.Delay(20, cts.Token).ConfigureAwait(true);
		}
	}
}
