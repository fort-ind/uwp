using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using FlaUI.Core.AutomationElements;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Fort.ind_UWP.UiTests
{
    [TestClass]
    public sealed class SmokeTests
    {
        private static readonly string[] NavItemKeys =
        {
            "MainHome.Content", "MainGames.Content", "MainBetaPrograms.Content", "ProfileNavItem.Content", "MainSocial.Content", "MainChat.Content"
        };

        private static readonly string[] SettingsCategoryKeys =
        {
            "SettingsCategoryPersonalization", "SettingsCategoryAccount", "SettingsCategoryNotifications", "SettingsCategoryStorage", "SettingsCategoryAbout"
        };

        private readonly List<string> _issues = new List<string>();

        private readonly StringBuilder _report = new StringBuilder();

        private AppSession _session;

        private string _outputFolder;

        private int _shot;

        public TestContext TestContext { get; set; }

        private static string Setting(string name)
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value)) Assert.Inconclusive(name + " is not set. Run the smoke test through scripts/Test-App.ps1 -Ui.");
            return value;
        }

        [TestMethod]
        public void EveryPageOpens()
        {
            var aumid = Setting("FORT_UI_AUMID");
            var installLocation = Setting("FORT_UI_INSTALL");
            var family = Setting("FORT_UI_FAMILY");
            var repoRoot = Setting("FORT_UI_REPO");
            var themes = Environment.GetEnvironmentVariable("FORT_UI_THEMES") ?? "both";
            _outputFolder = Environment.GetEnvironmentVariable("FORT_UI_OUT")
                            ?? Path.Join(repoRoot, "tests", "UiTests", "TestResults", "smoke", DateTime.Now.ToString("yyyyMMdd-HHmmss"));

            if (IsAlreadyRunning(installLocation)) Assert.Inconclusive("fort.uwp is already running from " + installLocation + ". Close it first; the smoke test needs a fresh launch and only closes the copy it started.");

            var logPath = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", family, "LocalState", "logs", "app.log");
            var logStart = File.Exists(logPath) ? new FileInfo(logPath).Length : 0L;
            var launched = Stopwatch.StartNew();

            _session = AppSession.Launch(aumid, Path.Join(repoRoot, "Fort.ind UWP", "Strings", "en-US", "Resources.resw"));
            Line("Launched in " + launched.ElapsedMilliseconds + " ms (pid " + _session.ProcessId + ")");

            using (_session)
            {
                string originalTheme = null;
                try
                {
                    if (themes == "both")
                    {
                        originalTheme = CurrentTheme();
                        foreach (var theme in new[] { "ThemeLightRadio", "ThemeDarkRadio" })
                        {
                            SetTheme(theme);
                            Walk(theme == "ThemeLightRadio" ? "light" : "dark");
                        }
                    }
                    else
                    {
                        Walk("current");
                    }
                }
                catch (Exception ex)
                {
                    _issues.Add("The walk stopped: " + ex.GetType().Name + ": " + ex.Message);
                }
                finally
                {
                    if (originalTheme != null && !_session.HasExited)
                    {
                        try
                        {
                            SetTheme(originalTheme);
                            var restored = _session.FindByIdNow(originalTheme);
                            if (restored != null && restored.Patterns.SelectionItem.Pattern.IsSelected.Value)
                            {
                                Line("Theme put back to " + originalTheme);
                            }
                            else
                            {
                                _issues.Add("The theme was not put back to " + originalTheme);
                            }
                        }
                        catch (Exception ex)
                        {
                            _issues.Add("Could not put the theme back to " + originalTheme + ": " + ex.Message);
                        }
                    }

                    CollectLoggedErrors(logPath, logStart);
                }
            }

            File.WriteAllText(Path.Join(EnsureOutputFolder(), "report.txt"), _report + Environment.NewLine + string.Join(Environment.NewLine, _issues));
            TestContext.WriteLine(_report.ToString());
            TestContext.WriteLine("Screenshots and report: " + _outputFolder);

            Assert.AreEqual(0, _issues.Count, Environment.NewLine + string.Join(Environment.NewLine, _issues) + Environment.NewLine + "Screenshots: " + _outputFolder);
        }

        private void Walk(string theme)
        {
            foreach (var name in NavItemKeys.Select(key => _session.Text(key)))
            {
                var item = _session.NavItem(name);
                if (item == null || item.IsOffscreen)
                {
                    Line(theme + ": " + name + " is not in the pane (skipped)");
                    continue;
                }

                Open(theme, name, () =>
                {
                    AppSession.Activate(item);
                    return AppSession.WaitSelected(item);
                });
            }

            var settings = _session.SettingsItem();
            if (settings == null)
            {
                _issues.Add(theme + ": the Settings item was not found");
                return;
            }

            var firstCategory = _session.Text(SettingsCategoryKeys[0]);
            Open(theme, "Settings", () =>
            {
                AppSession.Activate(settings);
                return _session.Button(firstCategory) != null;
            });

            foreach (var title in SettingsCategoryKeys.Select(key => _session.Text(key)))
            {
                Open(theme, "Settings - " + title, () =>
                {
                    var row = _session.Button(title);
                    if (row == null) return false;
                    AppSession.Activate(row);
                    return _session.WaitGone(() => _session.FindButtonNow(title));
                });

                var back = _session.ById("TitleBarBackButton");
                if (back != null && back.IsEnabled) AppSession.Activate(back);
                _session.Settle();
            }
        }

        private void Open(string theme, string page, Func<bool> navigate)
        {
            if (_session.HasExited) throw new InvalidOperationException("the app is no longer running");

            var timer = Stopwatch.StartNew();
            var arrived = navigate();
            _session.Settle();
            var elapsed = timer.ElapsedMilliseconds;

            if (_session.HasExited)
            {
                _issues.Add(theme + ": the app exited while opening " + page);
                throw new InvalidOperationException("the app exited while opening " + page);
            }

            if (!arrived) _issues.Add(theme + ": " + page + " did not open");

            var dialog = _session.DismissDialog();
            if (dialog != null) _issues.Add(theme + ": a dialog appeared on " + page + ": " + dialog);

            _shot++;
            var file = Path.Join(EnsureOutputFolder(), theme, _shot.ToString("00") + "-" + Safe(page) + ".png");
            _session.Screenshot(file);
            Line(theme + ": " + page + " - " + (arrived ? "ok" : "NOT OPENED") + " in " + elapsed + " ms");
        }

        private string CurrentTheme()
        {
            OpenPersonalization();
            foreach (var id in new[] { "ThemeSystemRadio", "ThemeLightRadio", "ThemeDarkRadio" })
            {
                var radio = _session.ById(id);
                if (radio != null && radio.Patterns.SelectionItem.IsSupported && radio.Patterns.SelectionItem.Pattern.IsSelected.Value) return id;
            }

            return "ThemeSystemRadio";
        }

        private void SetTheme(string radioId)
        {
            OpenPersonalization();
            var radio = _session.ById(radioId);
            if (radio == null) throw new InvalidOperationException(radioId + " was not found on Settings - Personalization");

            radio.Patterns.SelectionItem.Pattern.Select();
            _session.Settle();
        }

        private void OpenPersonalization()
        {
            var radio = _session.FindByIdNow("ThemeLightRadio");
            if (radio != null && !radio.IsOffscreen) return;

            var settings = _session.SettingsItem();
            if (settings == null) throw new InvalidOperationException("the Settings item was not found");
            AppSession.Activate(settings);
            var row = _session.Button(_session.Text("SettingsCategoryPersonalization"));
            if (row == null) throw new InvalidOperationException("the Personalization row was not found on Settings");
            AppSession.Activate(row);
            if (_session.ById("ThemeLightRadio") == null) throw new InvalidOperationException("the theme buttons did not appear on Settings - Personalization");
            _session.Settle();
        }

        private void CollectLoggedErrors(string logPath, long logStart)
        {
            if (!File.Exists(logPath)) return;

            string added;
            using (var stream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length < logStart) logStart = 0;
                stream.Seek(logStart, SeekOrigin.Begin);
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    added = reader.ReadToEnd();
                }
            }

            var errors = added.Split(new[] { "\r\n" }, StringSplitOptions.None)
                              .Where(line => line.Contains(" ERROR ") || line.Contains(" CRASH "))
                              .ToList();
            Line("app.log: " + errors.Count + " error(s) logged during the run");
            _issues.AddRange(errors.Select(line => "app.log: " + line));
        }

        private static bool IsAlreadyRunning(string installLocation)
        {
            var found = false;
            foreach (var running in Process.GetProcessesByName("Fort.ind UWP"))
            {
                using (running)
                {
                    found |= IsFrom(running, installLocation);
                }
            }

            return found;
        }

        private static bool IsFrom(Process process, string installLocation)
        {
            try
            {
                var path = process.MainModule == null ? null : process.MainModule.FileName;
                return path == null || path.StartsWith(installLocation, StringComparison.OrdinalIgnoreCase);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return true;
            }
        }

        private string EnsureOutputFolder()
        {
            Directory.CreateDirectory(_outputFolder);
            return _outputFolder;
        }

        private void Line(string text)
        {
            _report.AppendLine(text);
        }

        private static string Safe(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            return new string(name.Select(ch => invalid.Contains(ch) || ch == ' ' ? '-' : ch).ToArray());
        }
    }
}
