using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace EmpireGame
{
    /// <summary>
    /// The ENN television at the top left of the map: whoever is speaking, as a large pixel portrait in front of
    /// their own set, with what they say typed below as closed captions. It replaced the scrolling ticker, which
    /// runs only while this is switched off (Enabled, kept with the art style in StartChoices). The message log is
    /// unchanged: every story is logged as before, and this only shows them. Nothing here touches the game.
    ///
    /// A story (NewsStory) is a list of segments, one speaker each: the anchor reads the headline, then a
    /// commentator, or the science desk as a two-shot. A segment's words are cut into caption pages that fit three
    /// lines; each page is typed at TypeRate, held long enough to read at ReadRate, and the mouth moves only while
    /// a page is typing. A click goes on to the next segment. Idle, it shows the empty studio, the ENN sign and the
    /// turn. The minimise button folds it to a small ENN tab; news that comes while it is folded is not saved up
    /// for later, because the log already has it.
    ///
    /// The whole control takes clicks, and nothing around it does: MainWindow puts it in a panel with no
    /// background, so the map beside it is still the map. Nothing in it can take keyboard focus, or the player's
    /// next Enter or Space would press it instead of ending the turn or finding the next unit.
    ///
    /// Built in code rather than XAML so that --render-preview can draw any moment of a story (ShowStill).
    /// </summary>
    public sealed class EnnTelevision : UserControl
    {
        /// <summary>Whether ENN is shown on the television (true) or the ticker. A preference, read at start-up from StartChoices.</summary>
        public static bool Enabled = true;

        /// <summary>Caption characters typed a second. Typing is quicker than reading so the words are ahead of the eye.</summary>
        public const double TypeRate = 30;
        /// <summary>Characters a second a viewer reads; a page stays up until that long has passed, and at least MinimumHold.</summary>
        public const double ReadRate = 14;
        public const double MinimumHold = 1.4;
        /// <summary>The pause between one speaker and the next, and after the last.</summary>
        public const double Gap = 0.5;
        /// <summary>How often the mouth opens and closes while the caption types.</summary>
        public const double MouthPeriod = 0.12;
        /// <summary>
        /// The characters three lines of the caption strip hold, the speaker's name included: a page is this less the
        /// name (PageRoom), so the General's long title does not push a page onto a fourth line, which would be cut off.
        /// </summary>
        public const int CaptionRoom = 114;

        /// <summary>The most characters of a speaker's words on one caption page.</summary>
        public static int PageRoom(NewsSpeaker speaker) => CaptionRoom - (NewsCommentators.SpeakerName(speaker).Length + 2);

        private const double ScreenWidth = NewsPortraits.SceneWidth * NewsPortraits.Scale;
        private const double ScreenHeight = NewsPortraits.SceneHeight * NewsPortraits.Scale;
        private const double CaptionHeight = 60;
        private const string IdleCaption = "No report on air. Every story is also in the message log.";
        private static readonly Brush Idle = new SolidColorBrush(Color.FromRgb(0x8A, 0x94, 0xA6));   // three lines at 12 pt: fixed, so the panels beside it do not move as captions change

        private readonly Border _set;          // the television, unfolded
        private readonly Border _tab;          // the folded tab
        private readonly Image _shot = new Image();
        private readonly Border _idle;
        private readonly TextBlock _idleTurn;
        private readonly Border _banner;
        private readonly Border _bug;
        private readonly Run _captionName = new Run();
        private readonly Run _captionText = new Run();
        private readonly TextBlock _caption;

        private readonly Queue<NewsStory> _waiting = new Queue<NewsStory>();
        private NewsStory? _story;
        private List<NewsSegment> _segments = new List<NewsSegment>();
        private int _segment;
        private List<string> _pages = new List<string>();
        private int _page;
        private double _clock;        // seconds into the current page, or into a gap
        private bool _inGap;
        private DispatcherTimer? _timer;
        private readonly Stopwatch _watch = new Stopwatch();
        private int _turn;

        public bool Minimised { get; private set; }

        public EnnTelevision()
        {
            Focusable = false;
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;

            RenderOptions.SetBitmapScalingMode(_shot, BitmapScalingMode.NearestNeighbor);
            _shot.Width = ScreenWidth;
            _shot.Height = ScreenHeight;
            _shot.Stretch = Stretch.None;
            _shot.SnapsToDevicePixels = true;

            // Idle: the ENN sign and the turn, over the empty studio
            _idleTurn = new TextBlock { Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) };
            var sign = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B)),
                Padding = new Thickness(14, 2, 14, 4),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock { Text = "ENN", Foreground = Brushes.White, FontSize = 34, FontWeight = FontWeights.Bold }
            };
            var idleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            idleStack.Children.Add(sign);
            idleStack.Children.Add(new TextBlock { Text = "Enterprise News Network", Foreground = new SolidColorBrush(Color.FromRgb(0xD9, 0xDE, 0xE8)), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            idleStack.Children.Add(_idleTurn);
            // Lifted above the desk, which takes the bottom of the studio shot
            _idle = new Border { Child = idleStack, Margin = new Thickness(0, 0, 0, 30), Background = new SolidColorBrush(Color.FromArgb(0x88, 0x0A, 0x10, 0x20)), Padding = new Thickness(18, 8, 18, 8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            _banner = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B)),
                VerticalAlignment = VerticalAlignment.Top,
                Padding = new Thickness(0, 2, 0, 3),
                Visibility = Visibility.Collapsed,
                Child = new TextBlock { Text = "SPECIAL REPORT", Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center }
            };
            _bug = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xCC, 0xC0, 0x39, 0x2B)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 6, 6),
                Padding = new Thickness(4, 0, 4, 1),
                Child = new TextBlock { Text = "ENN", Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.Bold }
            };

            var fold = new Border
            {
                Width = 20,
                Height = 18,
                Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x0A, 0x10, 0x20)),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0),
                Cursor = Cursors.Arrow,
                ToolTip = "Minimise the ENN television",
                Child = new TextBlock { Text = "–", Foreground = Brushes.White, FontSize = 13, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) }
            };
            // A Border, not a Button: a button can take focus, and then the player's Enter would fold the television
            fold.MouseLeftButtonDown += (_, e) => { e.Handled = true; Minimise(); };

            var screen = new Grid { Width = ScreenWidth, Height = ScreenHeight, ClipToBounds = true };
            screen.Children.Add(_shot);
            screen.Children.Add(_idle);
            screen.Children.Add(_banner);
            screen.Children.Add(_bug);
            screen.Children.Add(fold);

            _caption = new TextBlock { FontSize = 12, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
            _captionName.Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xCE, 0x46));
            _captionName.FontWeight = FontWeights.SemiBold;
            _caption.Inlines.Add(_captionName);
            _caption.Inlines.Add(_captionText);
            // As wide as the screen and no wider: left to size itself, a long caption widened the whole set
            var captionStrip = new Border { Background = Brushes.Black, Width = ScreenWidth, Height = CaptionHeight, Padding = new Thickness(8, 4, 8, 4), Child = _caption };

            var body = new StackPanel();
            body.Children.Add(screen);
            body.Children.Add(captionStrip);
            _set = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x28)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x55)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4),
                Cursor = Cursors.Hand,
                ToolTip = "ENN. Click for the next speaker. Every story is also in the message log.",
                Child = body
            };
            _set.MouseLeftButtonDown += (_, e) => { e.Handled = true; Skip(); };

            _tab = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x55)),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 3, 10, 4),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                ToolTip = "Show the ENN television",
                Child = new TextBlock { Text = "ENN", Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.Bold }
            };
            _tab.MouseLeftButtonDown += (_, e) => { e.Handled = true; Restore(); };

            var root = new Grid();
            root.Children.Add(_set);
            root.Children.Add(_tab);
            Content = root;
            Draw();
        }

        /// <summary>The turn shown on the idle screen.</summary>
        public int Turn
        {
            get => _turn;
            set { _turn = value; _idleTurn.Text = $"TURN {value}"; }
        }

        /// <summary>Puts a story on after whatever is already waiting. Folded, it is let go: the message log has it.</summary>
        public void Play(NewsStory story)
        {
            if (Minimised || story.Segments().Count == 0) return;
            _waiting.Enqueue(story);
            if (_story == null) NextStory();
            StartClock();
        }

        /// <summary>Back to the idle screen with nothing waiting: a new game, a loaded one, or the television switched off.</summary>
        public void Clear()
        {
            _waiting.Clear();
            _story = null;
            StopClock();
            Draw();
        }

        public void Minimise()
        {
            Minimised = true;
            Clear();
            _set.Visibility = Visibility.Collapsed;
            _tab.Visibility = Visibility.Visible;
        }

        public void Restore()
        {
            Minimised = false;
            _set.Visibility = Visibility.Visible;
            _tab.Visibility = Visibility.Collapsed;
            Draw();
        }

        /// <summary>Stops the clock for good, when the window closes.</summary>
        public void Stop() => StopClock();

        /// <summary>
        /// Developer aid for --render-preview: one moment of a story, standing still. typed is the characters of
        /// that page shown so far (all of it by default).
        /// </summary>
        internal void ShowStill(NewsStory story, int segment, int page = 0, int typed = int.MaxValue, bool mouthOpen = false)
        {
            StopClock();
            _waiting.Clear();
            _story = story;
            _segments = story.Segments();
            _segment = Math.Clamp(segment, 0, _segments.Count - 1);
            _pages = CaptionPages(_segments[_segment].Text, PageRoom(_segments[_segment].Speaker));
            _page = Math.Clamp(page, 0, _pages.Count - 1);
            _inGap = false;
            _clock = Math.Min(typed, _pages[_page].Length) / TypeRate;
            Draw(mouthOpen);
        }

        // A click: the next speaker, or the next story after the last
        private void Skip()
        {
            if (_story == null) return;
            if (_segment + 1 < _segments.Count) StartSegment(_segment + 1);
            else NextStory();
        }

        private void NextStory()
        {
            _story = _waiting.Count > 0 ? _waiting.Dequeue() : null;
            if (_story == null)
            {
                StopClock();
                Draw();
                return;
            }
            _segments = _story.Segments();
            StartSegment(0);
        }

        private void StartSegment(int index)
        {
            _segment = index;
            _pages = CaptionPages(_segments[index].Text, PageRoom(_segments[index].Speaker));
            _page = 0;
            _clock = 0;
            _inGap = false;
            Draw();
        }

        private static double HoldFor(string page) => Math.Max(MinimumHold, page.Length / ReadRate - page.Length / TypeRate);

        private void StartClock()
        {
            if (_story == null) return;
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(40) };
                _timer.Tick += (_, _) => Tick();
            }
            if (!_timer.IsEnabled)
            {
                _watch.Restart();
                _timer.Start();
            }
        }

        private void StopClock()
        {
            _timer?.Stop();
            _watch.Reset();
        }

        private void Tick()
        {
            if (_story == null) { StopClock(); return; }
            // Measured, not counted in ticks: a timer tick comes late while the AI turn holds the dispatcher, and
            // the captions should not then run slow
            double step = Math.Min(0.25, _watch.Elapsed.TotalSeconds);
            _watch.Restart();
            _clock += step;

            if (_inGap)
            {
                if (_clock < Gap) return;
                if (_segment + 1 < _segments.Count) StartSegment(_segment + 1);
                else NextStory();
                return;
            }

            string page = _pages[_page];
            if (_clock >= page.Length / TypeRate + HoldFor(page))
            {
                if (_page + 1 < _pages.Count) { _page++; _clock = 0; }
                else { _inGap = true; _clock = 0; }
            }
            Draw();
        }

        // Paints the screen for the present moment. mouthOpen is the previews' own choice; playing, it follows the clock.
        private void Draw(bool? mouthOpen = null)
        {
            if (_story == null)
            {
                _shot.Source = NewsPortraits.Shot(null, false);
                _idle.Visibility = Visibility.Visible;
                _banner.Visibility = Visibility.Collapsed;
                _bug.Visibility = Visibility.Collapsed;
                _captionName.Text = "";
                _captionText.Text = IdleCaption;
                _caption.Foreground = Idle;
                return;
            }

            NewsSegment segment = _segments[_segment];
            string page = _pages[_page];
            int shown = _inGap ? page.Length : Math.Min(page.Length, (int)(_clock * TypeRate + 1e-9));
            bool typing = !_inGap && shown < page.Length;
            bool open = mouthOpen ?? (typing && (int)(_clock / MouthPeriod) % 2 == 1);

            _shot.Source = NewsPortraits.Shot(segment.Speaker, open);
            _idle.Visibility = Visibility.Collapsed;
            _banner.Visibility = _story.Special ? Visibility.Visible : Visibility.Collapsed;
            _bug.Visibility = Visibility.Visible;
            _caption.Foreground = Brushes.White;
            _captionName.Text = NewsCommentators.SpeakerName(segment.Speaker).ToUpperInvariant() + ": ";
            _captionText.Text = page.Substring(0, shown);
        }

        /// <summary>
        /// Cuts a speaker's words into caption pages of at most most characters, as subtitles do: whole sentences to a
        /// page while they fit, and a sentence too long for one page cut at spaces into pages of about equal length.
        /// Filling each page to the brim left a last page of one word ("lives."), or broke a headline after "Emperor".
        /// A single word longer than a page is a page of its own. The pages, joined with spaces, are the words again.
        /// </summary>
        internal static List<string> CaptionPages(string text, int most)
        {
            var pages = new List<string>();
            string page = "";
            foreach (string sentence in System.Text.RegularExpressions.Regex.Split((text ?? "").Trim(), @"(?<=[.!?:])\s+"))
            {
                if (sentence.Length == 0) continue;
                if (sentence.Length > most)
                {
                    if (page.Length > 0) { pages.Add(page); page = ""; }
                    pages.AddRange(Even(sentence, most));
                }
                else if (page.Length == 0) page = sentence;
                else if (page.Length + 1 + sentence.Length <= most) page += " " + sentence;
                else { pages.Add(page); page = sentence; }
            }
            if (page.Length > 0 || pages.Count == 0) pages.Add(page);
            return pages;
        }

        // One long sentence as the fewest pages it needs, each about as long as the others
        private static IEnumerable<string> Even(string sentence, int most)
        {
            var words = new Queue<string>(sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            int left = sentence.Length;
            int pagesLeft = (left + most - 1) / most;
            while (words.Count > 0)
            {
                int target = (left + pagesLeft - 1) / Math.Max(1, pagesLeft);
                string page = words.Dequeue();
                while (words.Count > 0 && page.Length + 1 + words.Peek().Length <= most
                       && (pagesLeft <= 1 || page.Length + (1 + words.Peek().Length) / 2 < target))
                    page += " " + words.Dequeue();
                yield return page;
                left -= page.Length + 1;
                pagesLeft = Math.Max(1, pagesLeft - 1);
                if (words.Count > 0 && (left + most - 1) / most > pagesLeft) pagesLeft = (left + most - 1) / most;
            }
        }
    }
}
