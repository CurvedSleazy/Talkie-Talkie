using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Speech.Synthesis;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using SemaphoreSlim = System.Threading.SemaphoreSlim;

namespace PersonalVI
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new OverlayForm());
        }
    }

    internal sealed class OverlayForm : Form
    {
        private const int CollapsedWidth = 210;
        private const int CollapsedHeight = 52;
        private const int ExpandedWidth = 380;
        private const int ExpandedHeight = 462;
        private const string ElevenVoiceId = "kOpuDwfvBvPUcXMB4e5I";
        private readonly Color PanelColor = Color.FromArgb(11, 25, 36);
        private readonly Color Accent = Color.FromArgb(60, 210, 255);
        private readonly SpeechSynthesizer voice = new SpeechSynthesizer();
        private readonly Timer repositionTimer = new Timer();
        private readonly Timer clockTimer = new Timer();
        private readonly List<ViTimer> timers = new List<ViTimer>();
        private readonly HttpClient http = new HttpClient();
        private readonly SemaphoreSlim speechGate = new SemaphoreSlim(1, 1);
        private readonly Random personality = new Random();
        private readonly string stateDirectory;
        private Label titleLabel;
        private Label statusLabel;
        private Label clockLabel;
        private TextBox timerMinutes;
        private TextBox timerName;
        private TextBox weatherCity;
        private CheckBox autoWeather;
        private NumericUpDown weatherInterval;
        private ListBox activity;
        private Button muteButton;
        private bool expanded;
        private bool muted;
        private bool weatherRequestActive;
        private DateTime nextWeatherUpdate;

        public OverlayForm()
        {
            stateDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PersonalVI");
            Directory.CreateDirectory(stateDirectory);
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            http.Timeout = TimeSpan.FromSeconds(12);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("PersonalVI/0.1 (local desktop prototype)");

            ConfigureWindow();
            BuildInterface();
            LoadPrivateSettings();
            ConfigureVoice();
            ScheduleNextWeatherUpdate();

            repositionTimer.Interval = 2000;
            repositionTimer.Tick += delegate { PositionTopRight(); };
            repositionTimer.Start();
            clockTimer.Interval = 1000;
            clockTimer.Tick += ClockTick;
            clockTimer.Start();
            PositionTopRight();
            Log("VI initialized. Click the banner for controls.");
        }

        private void ConfigureWindow()
        {
            Text = "Personal VI";
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = true;
            BackColor = PanelColor;
            ForeColor = Color.White;
            ClientSize = new Size(CollapsedWidth, CollapsedHeight);
            Padding = new Padding(1);
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            MaximizeBox = false;
            MinimizeBox = false;
            Icon = SystemIcons.Information;
            Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Accent, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            };
        }

        private void BuildInterface()
        {
            titleLabel = new Label
            {
                Text = "●  VI active!",
                ForeColor = Accent,
                Font = new Font("Segoe UI Semibold", 12f, FontStyle.Bold),
                Location = new Point(14, 8),
                Size = new Size(180, 24),
                Cursor = Cursors.Hand
            };
            statusLabel = new Label
            {
                Text = "Click for controls",
                ForeColor = Color.FromArgb(165, 195, 210),
                Font = new Font("Segoe UI", 8f),
                Location = new Point(35, 31),
                Size = new Size(160, 16),
                Cursor = Cursors.Hand
            };
            titleLabel.Click += ToggleExpanded;
            statusLabel.Click += ToggleExpanded;
            Controls.Add(titleLabel);
            Controls.Add(statusLabel);

            Label section = MakeLabel("COMMAND INTERFACE", 16, 65, 210, 18, Accent, 8f, FontStyle.Bold);
            Controls.Add(section);
            clockLabel = MakeLabel("", 238, 65, 124, 18, Color.LightGray, 8f, FontStyle.Regular);
            clockLabel.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(clockLabel);

            timerName = MakeTextBox("Timer label", 16, 94, 205);
            timerMinutes = MakeTextBox("Minutes", 228, 94, 70);
            Button addTimer = MakeButton("START", 305, 93, 58);
            addTimer.Click += AddTimerClick;
            Controls.Add(timerName);
            Controls.Add(timerMinutes);
            Controls.Add(addTimer);

            weatherCity = MakeTextBox("Manila", 16, 133, 122);
            autoWeather = new CheckBox
            {
                Text = "AUTO",
                Checked = true,
                Location = new Point(146, 135),
                Size = new Size(57, 22),
                ForeColor = Accent,
                Font = new Font("Segoe UI Semibold", 7.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            weatherInterval = new NumericUpDown
            {
                Minimum = 5,
                Maximum = 1440,
                Value = 30,
                Increment = 5,
                Location = new Point(204, 133),
                Size = new Size(52, 25),
                BackColor = Color.FromArgb(232, 241, 244),
                ForeColor = Color.FromArgb(10, 25, 35)
            };
            Button weather = MakeButton("WEATHER", 264, 132, 99);
            weather.Click += async delegate { await SpeakWeather(false); };
            autoWeather.CheckedChanged += WeatherAutomationChanged;
            weatherInterval.ValueChanged += WeatherAutomationChanged;
            Controls.Add(weatherCity);
            Controls.Add(autoWeather);
            Controls.Add(weatherInterval);
            Controls.Add(weather);

            Button news = MakeButton("NEWS BRIEFING", 16, 172, 166);
            news.Click += async delegate { await SpeakNews(); };
            Button system = MakeButton("SYSTEM STATUS", 190, 172, 173);
            system.Click += delegate { SpeakSystemStatus(); };
            Controls.Add(news);
            Controls.Add(system);

            activity = new ListBox
            {
                Location = new Point(16, 217),
                Size = new Size(347, 145),
                BackColor = Color.FromArgb(6, 16, 24),
                ForeColor = Color.FromArgb(195, 224, 235),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
                HorizontalScrollbar = true
            };
            Controls.Add(activity);

            Button voiceSetup = MakeButton("VESPER VOICE SETUP", 16, 377, 347);
            voiceSetup.Click += ConfigureCloudVoice;
            Controls.Add(voiceSetup);

            muteButton = MakeButton("MUTE VOICE", 16, 414, 108);
            muteButton.Click += ToggleMute;
            Button collapse = MakeButton("COLLAPSE", 132, 414, 108);
            collapse.Click += ToggleExpanded;
            Button exit = MakeButton("EXIT", 248, 414, 115);
            exit.Click += delegate { Close(); };
            Controls.Add(muteButton);
            Controls.Add(collapse);
            Controls.Add(exit);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Open controls", null, delegate { SetExpanded(true); });
            menu.Items.Add("Configure Vesper voice", null, ConfigureCloudVoice);
            menu.Items.Add("Mute / unmute", null, ToggleMute);
            menu.Items.Add("Exit VI", null, delegate { Close(); });
            ContextMenuStrip = menu;
        }

        private Label MakeLabel(string text, int x, int y, int width, int height, Color color, float size, FontStyle style)
        {
            return new Label { Text = text, Location = new Point(x, y), Size = new Size(width, height), ForeColor = color, Font = new Font("Segoe UI", size, style) };
        }

        private TextBox MakeTextBox(string text, int x, int y, int width)
        {
            return new TextBox { Text = text, Location = new Point(x, y), Size = new Size(width, 25), BackColor = Color.FromArgb(232, 241, 244), ForeColor = Color.FromArgb(10, 25, 35), BorderStyle = BorderStyle.FixedSingle };
        }

        private Button MakeButton(string text, int x, int y, int width)
        {
            Button button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(20, 54, 70),
                ForeColor = Accent,
                Font = new Font("Segoe UI Semibold", 7.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderColor = Color.FromArgb(45, 130, 155);
            return button;
        }

        private void ToggleExpanded(object sender, EventArgs e) { SetExpanded(!expanded); }

        private void SetExpanded(bool value)
        {
            expanded = value;
            ClientSize = expanded ? new Size(ExpandedWidth, ExpandedHeight) : new Size(CollapsedWidth, CollapsedHeight);
            statusLabel.Text = expanded ? "Information interface online" : "Click for controls";
            PositionTopRight();
            Invalidate();
        }

        private void PositionTopRight()
        {
            Rectangle area = Screen.FromControl(this).WorkingArea;
            Location = new Point(area.Right - Width - 14, area.Top + 14);
        }

        private void ConfigureVoice()
        {
            try
            {
                voice.Rate = 1;
                voice.Volume = 90;
                InstalledVoice preferred = voice.GetInstalledVoices().FirstOrDefault(v => v.VoiceInfo.Gender == VoiceGender.Female);
                if (preferred != null) voice.SelectVoice(preferred.VoiceInfo.Name);
            }
            catch (Exception ex) { Log("Voice initialization warning: " + ex.Message); }
        }

        private void AddTimerClick(object sender, EventArgs e)
        {
            double minutes;
            if (!double.TryParse(timerMinutes.Text, out minutes) || minutes <= 0 || minutes > 10080)
            {
                Log("Timer rejected. Enter 0.1 to 10080 minutes.");
                return;
            }
            string name = timerName.Text.Trim();
            if (name.Length == 0 || name == "Timer label") name = "Timer";
            name = SanitizeForSpeech(name, 60);
            DateTime due = DateTime.Now.AddMinutes(minutes);
            timers.Add(new ViTimer(name, due));
            Log(name + " set for " + due.ToString("h:mm:ss tt") + ".");
            Speak(Choose(
                "Acknowledged. " + name + " is set for " + FriendlyDuration(TimeSpan.FromMinutes(minutes)) + ".",
                "Consider it handled, darling. " + name + " will conclude in " + FriendlyDuration(TimeSpan.FromMinutes(minutes)) + ".",
                "Naturally. I have scheduled " + name + " for " + FriendlyDuration(TimeSpan.FromMinutes(minutes)) + "."));
        }

        private void ClockTick(object sender, EventArgs e)
        {
            clockLabel.Text = DateTime.Now.ToString("ddd  h:mm:ss tt");
            List<ViTimer> elapsed = timers.Where(t => t.Due <= DateTime.Now).ToList();
            foreach (ViTimer timer in elapsed)
            {
                timers.Remove(timer);
                Log(timer.Name + " elapsed.");
                Speak(Choose(
                    "Attention. Your " + timer.Name + " has elapsed.",
                    "Darling, your " + timer.Name + " has elapsed. Precisely as scheduled.",
                    "Your " + timer.Name + " is complete. Do try to keep up."));
                FlashWindow();
            }
            if (!expanded && timers.Count > 0)
            {
                TimeSpan left = timers.OrderBy(t => t.Due).First().Due - DateTime.Now;
                statusLabel.Text = "Next timer: " + (left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"m\:ss"));
            }
            else if (!expanded) statusLabel.Text = "Click for controls";

            if (autoWeather != null && autoWeather.Checked && !weatherRequestActive && DateTime.Now >= nextWeatherUpdate)
            {
                ScheduleNextWeatherUpdate();
                BeginInvoke(new Action(async delegate { await SpeakWeather(true); }));
            }
        }

        private async Task SpeakWeather(bool automatic)
        {
            if (weatherRequestActive) return;
            weatherRequestActive = true;
            string city = weatherCity.Text.Trim();
            if (city.Length == 0) city = "Manila";
            if (!automatic) SetBusy("Retrieving weather data...");
            try
            {
                string url = "https://wttr.in/" + Uri.EscapeDataString(city) + "?format=%l:+%C,+%t,+feels+like+%f,+humidity+%h,+wind+%w";
                string response = await http.GetStringAsync(url);
                response = SanitizeForSpeech(response, 300).Replace("+", " ");
                Log("Weather: " + response);
                Speak(Choose(
                    "Weather update. " + response + ".",
                    "Your weather briefing, darling. " + response + ".",
                    "I have reviewed the weather. " + response + ". Plan accordingly."));
            }
            catch (Exception ex) { ReportNetworkFailure("weather", ex); }
            finally
            {
                weatherRequestActive = false;
                ScheduleNextWeatherUpdate();
                if (!automatic) ClearBusy();
            }
        }

        private void WeatherAutomationChanged(object sender, EventArgs e)
        {
            ScheduleNextWeatherUpdate();
            SavePrivateSettings();
            if (activity != null)
            {
                Log(autoWeather.Checked
                    ? "Automatic weather enabled every " + weatherInterval.Value + " minutes."
                    : "Automatic weather disabled.");
            }
        }

        private void ScheduleNextWeatherUpdate()
        {
            decimal interval = weatherInterval == null ? 30 : weatherInterval.Value;
            nextWeatherUpdate = DateTime.Now.AddMinutes((double)interval);
        }

        private async Task SpeakNews()
        {
            SetBusy("Retrieving current headlines...");
            try
            {
                string xmlText = await http.GetStringAsync("https://feeds.bbci.co.uk/news/world/rss.xml");
                XmlDocument document = new XmlDocument();
                document.XmlResolver = null;
                document.LoadXml(xmlText);
                XmlNodeList titleNodes = document.SelectNodes("/rss/channel/item/title");
                List<string> headlines = new List<string>();
                if (titleNodes != null)
                {
                    foreach (XmlNode node in titleNodes)
                    {
                        if (headlines.Count == 3) break;
                        string headline = SanitizeForSpeech(node.InnerText, 180);
                        if (headline.Length > 0) headlines.Add(headline);
                    }
                }
                if (headlines.Count == 0) throw new InvalidDataException("The news feed returned no headlines.");
                Log("BBC World: " + string.Join(" | ", headlines.ToArray()));
                StringBuilder briefing = new StringBuilder(Choose(
                    "World news briefing from B B C. ",
                    "I have prepared your world news briefing from B B C. ",
                    "The headlines, neatly arranged for you, from B B C. "));
                for (int i = 0; i < headlines.Count; i++) briefing.Append("Headline ").Append(i + 1).Append(". ").Append(headlines[i]).Append(". ");
                Speak(briefing.ToString());
            }
            catch (Exception ex) { ReportNetworkFailure("news", ex); }
            finally { ClearBusy(); }
        }

        private void SpeakSystemStatus()
        {
            try
            {
                DriveInfo drive = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady && d.Name.Equals(Path.GetPathRoot(Environment.SystemDirectory), StringComparison.OrdinalIgnoreCase));
                string disk = drive == null ? "Disk status unavailable" : Math.Round(drive.AvailableFreeSpace / 1073741824.0) + " gigabytes free on the system drive";
                TimeSpan uptime = TimeSpan.FromMilliseconds(Environment.TickCount & Int32.MaxValue);
                string message = Choose(
                    "System status. " + disk + ". Uptime is " + FriendlyDuration(uptime) + ".",
                    "Everything is behaving itself. " + disk + ". Uptime is " + FriendlyDuration(uptime) + ".",
                    "As expected, your system is under control. " + disk + ". Uptime is " + FriendlyDuration(uptime) + ".");
                Log(message);
                Speak(message);
            }
            catch (Exception ex) { Log("System status unavailable: " + ex.Message); }
        }

        private void ToggleMute(object sender, EventArgs e)
        {
            muted = !muted;
            muteButton.Text = muted ? "UNMUTE VOICE" : "MUTE VOICE";
            if (muted) voice.SpeakAsyncCancelAll();
            Log(muted ? "Voice output muted." : "Voice output restored.");
            SavePrivateSettings();
        }

        private async void Speak(string text)
        {
            if (muted) return;
            string key = LoadProtectedApiKey();
            if (!string.IsNullOrWhiteSpace(key))
            {
                await speechGate.WaitAsync();
                try
                {
                    await SpeakWithElevenLabs(text, key);
                    return;
                }
                catch (Exception ex)
                {
                    Log("Vesper cloud voice unavailable; using Windows voice. " + ex.Message);
                }
                finally { speechGate.Release(); }
            }
            try { voice.SpeakAsync(text); }
            catch (Exception ex) { Log("Speech error: " + ex.Message); }
        }

        private async Task SpeakWithElevenLabs(string text, string apiKey)
        {
            string endpoint = "https://api.elevenlabs.io/v1/text-to-speech/" + ElevenVoiceId + "?output_format=pcm_22050";
            string body = "{\"text\":\"" + JsonEscape(text) + "\",\"model_id\":\"eleven_flash_v2_5\",\"language_code\":\"en\",\"voice_settings\":{\"stability\":0.62,\"similarity_boost\":0.78,\"style\":0.18,\"use_speaker_boost\":true}}";
            using (HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, endpoint))
            {
                request.Headers.Add("xi-api-key", apiKey);
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");
                using (HttpResponseMessage response = await http.SendAsync(request))
                {
                    byte[] pcm = await response.Content.ReadAsByteArrayAsync();
                    if (!response.IsSuccessStatusCode)
                    {
                        string detail = Encoding.UTF8.GetString(pcm);
                        throw new InvalidOperationException("HTTP " + (int)response.StatusCode + ": " + SanitizeForSpeech(detail, 160));
                    }
                    byte[] wav = WrapPcmAsWav(pcm, 22050, 1, 16);
                    await Task.Run(delegate
                    {
                        using (MemoryStream stream = new MemoryStream(wav))
                        using (SoundPlayer player = new SoundPlayer(stream)) player.PlaySync();
                    });
                }
            }
        }

        private void ConfigureCloudVoice(object sender, EventArgs e)
        {
            using (Form dialog = new Form())
            {
                dialog.Text = "Vesper voice setup";
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ClientSize = new Size(440, 185);
                dialog.MaximizeBox = false;
                dialog.MinimizeBox = false;
                Label info = new Label
                {
                    Text = "Enter an ElevenLabs API key. It is encrypted for your Windows account and never written to the repository. Leave blank and save to return to the Windows voice.",
                    Location = new Point(16, 15),
                    Size = new Size(405, 52)
                };
                TextBox keyBox = new TextBox
                {
                    UseSystemPasswordChar = true,
                    Location = new Point(16, 73),
                    Size = new Size(405, 25),
                    Text = string.IsNullOrEmpty(LoadProtectedApiKey()) ? "" : "unchanged"
                };
                Button save = new Button { Text = "Save", Location = new Point(255, 120), Size = new Size(80, 30), DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = "Cancel", Location = new Point(341, 120), Size = new Size(80, 30), DialogResult = DialogResult.Cancel };
                dialog.Controls.AddRange(new Control[] { info, keyBox, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    if (keyBox.Text != "unchanged") SaveProtectedApiKey(keyBox.Text.Trim());
                    Log(string.IsNullOrEmpty(LoadProtectedApiKey()) ? "Windows voice selected." : "Vesper cloud voice configured.");
                }
            }
        }

        private string ApiKeyPath { get { return Path.Combine(stateDirectory, "elevenlabs.key"); } }

        private string LoadProtectedApiKey()
        {
            try
            {
                if (!File.Exists(ApiKeyPath)) return "";
                byte[] protectedBytes = Convert.FromBase64String(File.ReadAllText(ApiKeyPath));
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser));
            }
            catch { return ""; }
        }

        private void SaveProtectedApiKey(string apiKey)
        {
            Directory.CreateDirectory(stateDirectory);
            if (string.IsNullOrEmpty(apiKey))
            {
                if (File.Exists(ApiKeyPath)) File.Delete(ApiKeyPath);
                return;
            }
            byte[] protectedBytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(apiKey), null, DataProtectionScope.CurrentUser);
            File.WriteAllText(ApiKeyPath, Convert.ToBase64String(protectedBytes));
        }

        private string Choose(params string[] lines) { return lines[personality.Next(lines.Length)]; }

        private static string JsonEscape(string value)
        {
            if (value == null) return "";
            return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        private static byte[] WrapPcmAsWav(byte[] pcm, int sampleRate, short channels, short bitsPerSample)
        {
            using (MemoryStream output = new MemoryStream())
            using (BinaryWriter writer = new BinaryWriter(output))
            {
                short blockAlign = (short)(channels * bitsPerSample / 8);
                int bytesPerSecond = sampleRate * blockAlign;
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + pcm.Length);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write(channels);
                writer.Write(sampleRate);
                writer.Write(bytesPerSecond);
                writer.Write(blockAlign);
                writer.Write(bitsPerSample);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(pcm.Length);
                writer.Write(pcm);
                writer.Flush();
                return output.ToArray();
            }
        }

        private void Log(string message)
        {
            if (activity == null) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), message); return; }
            activity.Items.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + message);
            while (activity.Items.Count > 100) activity.Items.RemoveAt(activity.Items.Count - 1);
        }

        private void SetBusy(string text) { statusLabel.Text = text; UseWaitCursor = true; }
        private void ClearBusy() { UseWaitCursor = false; statusLabel.Text = expanded ? "Information interface online" : "Click for controls"; }
        private void ReportNetworkFailure(string service, Exception ex) { Log("Unable to retrieve " + service + ": " + ex.Message); Speak("The " + service + " service is currently unavailable."); }

        private static string SanitizeForSpeech(string input, int maxLength)
        {
            if (input == null) return "";
            string clean = new string(input.Where(c => !char.IsControl(c) || c == ' ').ToArray());
            clean = clean.Replace("<", " ").Replace(">", " ").Trim();
            return clean.Length <= maxLength ? clean : clean.Substring(0, maxLength).Trim();
        }

        private static string FriendlyDuration(TimeSpan span)
        {
            if (span.TotalDays >= 1) return Math.Floor(span.TotalDays) + " days";
            if (span.TotalHours >= 1) return Math.Floor(span.TotalHours) + " hours and " + span.Minutes + " minutes";
            if (span.TotalMinutes >= 1) return Math.Floor(span.TotalMinutes) + " minutes";
            return Math.Max(1, Math.Round(span.TotalSeconds)) + " seconds";
        }

        private void FlashWindow()
        {
            Color old = BackColor;
            BackColor = Color.FromArgb(25, 88, 105);
            Timer flash = new Timer { Interval = 500 };
            flash.Tick += delegate { BackColor = old; flash.Stop(); flash.Dispose(); };
            flash.Start();
        }

        private string SettingsPath { get { return Path.Combine(stateDirectory, "settings.txt"); } }

        private void LoadPrivateSettings()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return;
                foreach (string line in File.ReadAllLines(SettingsPath))
                {
                    if (line.StartsWith("city=")) weatherCity.Text = line.Substring(5);
                    if (line == "muted=true") muted = true;
                    if (line == "autoWeather=false") autoWeather.Checked = false;
                    if (line.StartsWith("weatherInterval="))
                    {
                        decimal interval;
                        if (decimal.TryParse(line.Substring(16), out interval) && interval >= weatherInterval.Minimum && interval <= weatherInterval.Maximum)
                            weatherInterval.Value = interval;
                    }
                }
                muteButton.Text = muted ? "UNMUTE VOICE" : "MUTE VOICE";
            }
            catch (Exception ex) { Log("Settings could not be read: " + ex.Message); }
        }

        private void SavePrivateSettings()
        {
            try
            {
                Directory.CreateDirectory(stateDirectory);
                File.WriteAllLines(SettingsPath, new[]
                {
                    "city=" + SanitizeForSpeech(weatherCity.Text, 80),
                    "muted=" + muted.ToString().ToLowerInvariant(),
                    "autoWeather=" + autoWeather.Checked.ToString().ToLowerInvariant(),
                    "weatherInterval=" + weatherInterval.Value
                });
            }
            catch (Exception ex) { Log("Settings could not be saved: " + ex.Message); }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SavePrivateSettings();
            repositionTimer.Stop();
            clockTimer.Stop();
            voice.SpeakAsyncCancelAll();
            voice.Dispose();
            http.Dispose();
            speechGate.Dispose();
            base.OnFormClosing(e);
        }

        private sealed class ViTimer
        {
            public readonly string Name;
            public readonly DateTime Due;
            public ViTimer(string name, DateTime due) { Name = name; Due = due; }
        }
    }
}
