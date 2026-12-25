using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using DraftEngine.App.Services.Privacy;
using DraftEngine.App.Services.Settings;
using DraftEngine.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace DraftEngine.App.Tests;

/// <summary>
/// Log privacy: settings, reset and export paths that can contain the Windows user name,
/// API keys and file names must never reach the log. Only generic messages and counts may.
/// </summary>
public sealed class LogPrivacyTests : IClassFixture<StartupFixture>
{
    private const string UserMarker = "LOGPRIVACYUSERMARKER42";
    private const string SecretMarker = "sk-LOGPRIVACY-SECRET-MARKER";
    private readonly StartupFixture _fixture;

    public LogPrivacyTests(StartupFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Settings_SaveAndLoad_LogGenericMessage_WithoutPathOrApiKey()
    {
        var root = Path.Combine(
            Path.GetTempPath(), "draftengine-log-privacy", Guid.NewGuid().ToString("N"), UserMarker, "AppData", "DraftEngine");
        Directory.CreateDirectory(root);
        var settingsPath = Path.Combine(root, "settings.json");
        var sink = new CollectingSink();
        var previousLogger = Log.Logger;
        Log.Logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        try
        {
            var service = new AppSettingsService(new EncodingProtector(), new NullHttpClientFactory(), settingsPath);
            var settings = service.Current;
            settings.OpenAiApiKey = SecretMarker;
            await service.SaveAsync(settings);

            var log = sink.Text;
            Assert.Contains("Settings saved.", log);
            Assert.DoesNotContain(UserMarker, log);
            Assert.DoesNotContain(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), log);
            Assert.DoesNotContain(settingsPath, log);
            Assert.DoesNotContain(SecretMarker, log);
            Assert.True(File.Exists(settingsPath));

            // A corrupt file logs a warning without the path, the user name or the content.
            File.WriteAllText(settingsPath, "{\"OpenAiApiKeyProtected\": \"" + SecretMarker + "\", broken");
            _ = new AppSettingsService(new EncodingProtector(), new NullHttpClientFactory(), settingsPath);

            log = sink.Text;
            Assert.Contains("Could not read settings file; using defaults.", log);
            Assert.DoesNotContain(UserMarker, log);
            Assert.DoesNotContain(settingsPath, log);
            Assert.DoesNotContain(SecretMarker, log);
        }
        finally
        {
            Log.Logger = previousLogger;
            TryDeleteDirectory(Path.GetDirectoryName(Path.GetDirectoryName(root))!);
        }
    }

    [Fact]
    public async Task LocalDataReset_FileDeleteFailure_LogsNoPathOrFileName()
    {
        var root = Path.Combine(Path.GetTempPath(), "draftengine-log-privacy", Guid.NewGuid().ToString("N"), UserMarker, "DraftEngine");
        Directory.CreateDirectory(root);
        var settingsPath = Path.Combine(root, "settings.json");
        var sink = new CollectingSink();
        var previousLogger = Log.Logger;
        var previousDataDir = Environment.GetEnvironmentVariable("DRAFTENGINE_DATA_DIR");
        Log.Logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        FileStream? lockHandle = null;
        try
        {
            Environment.SetEnvironmentVariable("DRAFTENGINE_DATA_DIR", root);
            File.WriteAllText(settingsPath, "{}");
            // Hold the file open so the delete fails; the service must log the failure without names.
            lockHandle = new FileStream(settingsPath, FileMode.Open, FileAccess.Read, FileShare.None);

            var service = new LocalDataResetService(
                _fixture.Provider.GetRequiredService<IDatabaseContextFactory>(),
                settingsService: null);
            var result = await service.ResetAsync();

            Assert.True(result.FilesNotRemoved >= 1);
            var log = sink.Text;
            Assert.Contains("Could not remove a local data file", log);
            Assert.DoesNotContain(UserMarker, log);
            Assert.DoesNotContain(root, log);
            Assert.DoesNotContain(settingsPath, log);
            Assert.DoesNotContain("settings.json", log);
        }
        finally
        {
            lockHandle?.Dispose();
            Environment.SetEnvironmentVariable("DRAFTENGINE_DATA_DIR", previousDataDir);
            Log.Logger = previousLogger;
            TryDeleteDirectory(Path.GetDirectoryName(Path.GetDirectoryName(root))!);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (IOException)
        {
            // The temp folder is disposable.
        }
    }

    private sealed class CollectingSink : ILogEventSink
    {
        private readonly StringBuilder _text = new();
        private readonly object _gate = new();

        public void Emit(LogEvent logEvent)
        {
            lock (_gate)
            {
                _text.Append(logEvent.RenderMessage());
                if (logEvent.Exception is not null)
                {
                    _text.Append(' ').Append(logEvent.Exception.Message);
                }
                _text.Append('\n');
            }
        }

        public string Text
        {
            get
            {
                lock (_gate)
                {
                    return _text.ToString();
                }
            }
        }
    }

    /// <summary>Reversible stand-in for DPAPI: DPAPI itself is unavailable in some test hosts.</summary>
    private sealed class EncodingProtector : ISecretProtector
    {
        public string Protect(string plaintext) =>
            "enc:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plaintext));

        public string? Unprotect(string protectedValue)
        {
            if (string.IsNullOrEmpty(protectedValue)) return null;
            if (!protectedValue.StartsWith("enc:", StringComparison.Ordinal)) return null;
            try
            {
                return Encoding.UTF8.GetString(Convert.FromBase64String(protectedValue[4..]));
            }
            catch (FormatException)
            {
                return null;
            }
        }
    }

    private sealed class NullHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }
}
