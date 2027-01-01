namespace SampleKestrelShutdownTimeout.WebApp;

/// <summary>
/// The final task takes 35 seconds.
/// </summary>
public class TimeBackgroundService(
	ILogger<TimeBackgroundService> logger,
	TimeProvider timeProvider,
	GlobalSettings globalSettings) : ShutdownTaskBackgroundService(logger, timeProvider, globalSettings, seconds: 35);
