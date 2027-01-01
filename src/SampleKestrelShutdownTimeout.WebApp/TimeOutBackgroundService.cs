namespace SampleKestrelShutdownTimeout.WebApp;

/// <summary>
/// The final task takes 45 seconds.
/// </summary>
public class TimeOutBackgroundService(
	ILogger<TimeBackgroundService> logger,
	TimeProvider timeProvider,
	GlobalSettings globalSettings) : ShutdownTaskBackgroundService(logger, timeProvider, globalSettings, seconds: 45);
