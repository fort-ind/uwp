using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace Fort.ind_UWP.UiTests
{
    internal sealed class AppSession : IDisposable
    {
        private static readonly TimeSpan LaunchTimeout = TimeSpan.FromSeconds(45);

        private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(10);

        private readonly Application _app;

        private readonly UIA3Automation _automation;

        private readonly Dictionary<string, string> _strings;

        private AppSession(Application app, UIA3Automation automation, Dictionary<string, string> strings)
        {
            _app = app;
            _automation = automation;
            _strings = strings;
        }

        public AutomationElement Frame { get; private set; }

        public AutomationElement Core { get; private set; }

        public int ProcessId
        {
            get { return _app.ProcessId; }
        }

        public bool HasExited
        {
            get
            {
                try
                {
                    using (var process = Process.GetProcessById(_app.ProcessId))
                    {
                        return process.HasExited;
                    }
                }
                catch (ArgumentException)
                {
                    return true;
                }
            }
        }

        public static AppSession Launch(string appUserModelId, string reswPath)
        {
            var strings = XDocument.Load(reswPath).Root.Elements("data")
                .ToDictionary(data => (string)data.Attribute("name"), data => (string)data.Element("value") ?? "", StringComparer.Ordinal);

            var app = Application.LaunchStoreApp(appUserModelId);
            var session = new AppSession(app, new UIA3Automation(), strings);
            session.FindWindow();
            return session;
        }

        public string Text(string key)
        {
            string value;
            if (!_strings.TryGetValue(key, out value)) throw new KeyNotFoundException("Resources.resw has no " + key);
            return value;
        }

        private void FindWindow()
        {
            var found = Retry.WhileNull(() =>
            {
                foreach (var frame in _automation.GetDesktop().FindAllChildren(cf => cf.ByClassName("ApplicationFrameWindow")))
                {
                    var core = frame.FindFirstChild(cf => cf.ByClassName("Windows.UI.Core.CoreWindow").And(cf.ByProcessId(_app.ProcessId)));
                    if (core != null) return Tuple.Create(frame, core);
                }

                return null;
            }, LaunchTimeout, TimeSpan.FromMilliseconds(250), throwOnTimeout: false, ignoreException: true).Result;

            if (found == null) throw new TimeoutException("fort.uwp's window did not appear within " + LaunchTimeout.TotalSeconds + " s");

            Frame = found.Item1;
            Core = found.Item2;
        }

        public AutomationElement WaitFor(Func<AutomationElement> find, TimeSpan? timeout = null)
        {
            return Retry.WhileNull(find, timeout ?? StepTimeout, TimeSpan.FromMilliseconds(200), throwOnTimeout: false, ignoreException: true).Result;
        }

        public bool WaitGone(Func<AutomationElement> find)
        {
            return Retry.WhileFalse(() => find() == null, StepTimeout, TimeSpan.FromMilliseconds(200), throwOnTimeout: false, ignoreException: true).Result;
        }

        public AutomationElement FindButtonNow(string name)
        {
            return Core.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName(name)));
        }

        public AutomationElement FindByIdNow(string automationId)
        {
            return Core.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
        }

        public AutomationElement NavItem(string name)
        {
            return WaitFor(() => Core.FindFirstDescendant(cf => cf.ByControlType(ControlType.ListItem).And(cf.ByName(name))), TimeSpan.FromSeconds(3));
        }

        public AutomationElement SettingsItem()
        {
            return WaitFor(() => Core.FindFirstDescendant(cf => cf.ByAutomationId("SettingsNavPaneItem"))
                                 ?? Core.FindFirstDescendant(cf => cf.ByControlType(ControlType.ListItem).And(cf.ByName("Settings"))),
                           TimeSpan.FromSeconds(3));
        }

        public AutomationElement Button(string name)
        {
            return WaitFor(() => Core.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName(name))));
        }

        public AutomationElement ById(string automationId)
        {
            return WaitFor(() => Core.FindFirstDescendant(cf => cf.ByAutomationId(automationId)));
        }

        public static void Activate(AutomationElement element)
        {
            if (element.Patterns.Invoke.IsSupported)
            {
                element.Patterns.Invoke.Pattern.Invoke();
            }
            else
            {
                element.Click();
            }
        }

        public static bool WaitSelected(AutomationElement element)
        {
            if (!element.Patterns.SelectionItem.IsSupported) return true;

            return Retry.WhileFalse(() => element.Patterns.SelectionItem.Pattern.IsSelected.Value,
                                    StepTimeout, TimeSpan.FromMilliseconds(200), throwOnTimeout: false, ignoreException: true).Result;
        }

        public string DismissDialog()
        {
            var dialog = Core.FindFirstDescendant(cf => cf.ByClassName("ContentDialog"));
            if (dialog == null) return null;

            var text = string.Join(" | ", dialog.FindAllDescendants(cf => cf.ByControlType(ControlType.Text))
                                                .Select(element => element.Name)
                                                .Where(name => !string.IsNullOrWhiteSpace(name)));
            var close = dialog.FindFirstDescendant(cf => cf.ByAutomationId("CloseButton"));
            if (close != null) Activate(close);
            return string.IsNullOrEmpty(text) ? "(a dialog with no text)" : text;
        }

        public void Settle()
        {
            Thread.Sleep(900);
        }

        public void Screenshot(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Frame.SetForeground();
            Thread.Sleep(250);
            Capture.Element(Frame).ToFile(path);
        }

        public void Dispose()
        {
            using (_automation)
            {
                CloseApp();
            }
        }

        private void CloseApp()
        {
            try
            {
                if (!HasExited && Frame.Patterns.Window.IsSupported) Frame.Patterns.Window.Pattern.Close();
                if (!Retry.WhileFalse(() => HasExited, TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(250), throwOnTimeout: false).Result)
                {
                    using (var process = Process.GetProcessById(_app.ProcessId))
                    {
                        process.Kill();
                    }
                }
            }
            catch (ArgumentException)
            {
                Trace.WriteLine("AppSession: the app had already closed");
            }
        }
    }
}
