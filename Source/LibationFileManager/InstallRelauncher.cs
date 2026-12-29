using System;
using System.Diagnostics;
using System.IO;

namespace LibationFileManager;

/// <summary>
/// Starts a fresh copy of Libation when the running one cannot carry on by itself: after startup repaired the
/// install folder underneath it, or to show the UI in another language.
/// <para/>
/// After a repair, the process has already loaded the assemblies that the rollback just replaced on disk.
/// Restarting is the only way to pick up the restored files, so the user is asked whether to do it now.
/// </summary>
public static class InstallRelauncher
{
	/// <summary>
	/// Set on the child process so it knows not to offer a restart of its own.
	/// <para/>
	/// A rollback deletes the pending upgrade marker before it returns, so it normally cannot happen twice.
	/// But that delete is best-effort and swallows its own failure, and a marker that outlives a rollback
	/// would otherwise mean every launch rolls back and offers to restart again. One relaunch, then.
	/// </summary>
	public const string RelaunchedEnvironmentVariable = "LIBATION_RELAUNCHED_AFTER_ROLLBACK";

	/// <summary>Set on the child of <see cref="TryRestart"/>, which starts while this process is still closing.</summary>
	public const string RestartedEnvironmentVariable = "LIBATION_RESTARTED";

	/// <summary>
	/// How long a process started by <see cref="TryRestart"/> should wait for the one before it to exit and let
	/// go of the single-instance lock. Zero in a process that was started any other way.
	/// </summary>
	public static TimeSpan PreviousInstanceTimeout
		=> Environment.GetEnvironmentVariable(RestartedEnvironmentVariable) == "1" ? TimeSpan.FromSeconds(30) : TimeSpan.Zero;

	/// <summary>True when this process was started by <see cref="TryRelaunch"/>.</summary>
	public static bool WasRelaunched
		=> Environment.GetEnvironmentVariable(RelaunchedEnvironmentVariable) == "1";

	/// <summary>
	/// Overridable so tests can assert on the decision to relaunch without starting a process.
	/// </summary>
	public static Func<ProcessStartInfo, bool> StartProcess { get; set; } = startInfo => Process.Start(startInfo) is not null;

	/// <summary>
	/// Starts a new Libation process after a rollback. Best effort: if it does not work the user can start
	/// Libation themselves, which is what the message tells them to do anyway.
	/// </summary>
	/// <returns>True when a new process was started.</returns>
	public static bool TryRelaunch() => TryStart(RelaunchedEnvironmentVariable);

	/// <summary>
	/// Starts a new Libation process to replace this one, which the user has just closed. The new one waits for
	/// this one to exit before it opens the database. Best effort, like <see cref="TryRelaunch"/>.
	/// </summary>
	/// <returns>True when a new process was started.</returns>
	public static bool TryRestart() => TryStart(RestartedEnvironmentVariable);

	private static bool TryStart(string markerVariable)
	{
		try
		{
			var executable = Environment.ProcessPath;
			if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
			{
				StartupLog.Error($"Cannot restart Libation: no executable at '{executable}'");
				return false;
			}

			// UseShellExecute must stay false: setting an environment variable for the child is not allowed
			// with the shell, and the marker is what stops a restart loop.
			var startInfo = new ProcessStartInfo(executable)
			{
				// A rollback has just rewritten the install folder, so start from it rather than inheriting a stale one.
				WorkingDirectory = Configuration.ProcessDirectory,
				UseShellExecute = false,
			};
			// The child inherits this process's variables, so drop the marker this process was started with.
			startInfo.Environment.Remove(RelaunchedEnvironmentVariable);
			startInfo.Environment.Remove(RestartedEnvironmentVariable);
			startInfo.Environment[markerVariable] = "1";

			var started = StartProcess(startInfo);
			StartupLog.Information(started
				? $"Restarting Libation from {executable}"
				: $"Could not restart Libation from {executable}");

			return started;
		}
		catch (Exception ex)
		{
			StartupLog.Error(ex, "Could not restart Libation");
			return false;
		}
	}
}
