using Notadesigner.Approximato.Core;
using Notadesigner.Approximato.Windows.Controls;
using Notadesigner.Approximato.Windows.Properties;
using Serilog;
using System.ComponentModel;

namespace Notadesigner.Approximato.Windows
{
    public partial class MainForm : Form
    {
        private readonly IReadOnlyDictionary<TimerState, Image> TimerStateIcons = new Dictionary<TimerState, Image>()
        {
            { TimerState.Abandoned, GuiRunnerResources.TimerStateAbandoned },
            { TimerState.End, GuiRunnerResources.TimerStateStopped },
            { TimerState.Finished, GuiRunnerResources.TimerStateRelaxed },
            { TimerState.Focused, GuiRunnerResources.TimerStateFocused },
            { TimerState.Interrupted, GuiRunnerResources.TimerStateInterrupted },
            { TimerState.Refreshed, GuiRunnerResources.TimerStateRefreshed },
            { TimerState.Relaxed, GuiRunnerResources.TimerStateRelaxed },
            { TimerState.Stopped, GuiRunnerResources.TimerStateStopped }
        };

        private readonly TextProgressBar _activeProgressBar = ProgressBarFactory.Create(SystemColors.Highlight);

        private TimeSpan _elapsedDuration = TimeSpan.Zero;

        private TimeSpan _totalDuration = TimeSpan.Zero;

        private int _focusCounter = 0;

        private TimerState _timerState = TimerState.Begin;

        private readonly ILogger _logger = Log.ForContext<MainForm>();

        public MainForm()
        {
            InitializeComponent();

            Icon = GuiRunnerResources.MainIcon;
            Text = GuiRunnerResources.ProductName;

            progressBarsContainer.Controls.Add(_activeProgressBar);

            VisibleChanged += (s, e) =>
            {
                if (Visible)
                {
                    var rect = Screen.PrimaryScreen?.WorkingArea ?? new(0, 0, 100, 100);
                    Location = new Point(rect.Right - Width - Width, rect.Top);
                }
            };
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TimeSpan ElapsedDuration
        {
            get => _elapsedDuration;

            set
            {
                if (_elapsedDuration == value)
                {
                    return;
                }

                _elapsedDuration = value;
                if (InvokeRequired)
                {
                    Invoke(() => SetElapsedDuration(value));
                }
                else
                {
                    SetElapsedDuration(value);
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TimeSpan TotalDuration
        {
            get => _totalDuration;

            set
            {
                if (_totalDuration == value)
                {
                    return;
                }

                _totalDuration = value;
                if (InvokeRequired)
                {
                    Invoke(() => SetTotalDuration(value));
                }
                else
                {
                    SetTotalDuration(value);
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int FocusCounter
        {
            get => _focusCounter;

            set
            {
                if (_focusCounter == value)
                {
                    return;
                }

                _focusCounter = value;
                if (InvokeRequired)
                {
                    Invoke(() => SetRoundCounter(value));
                }
                else
                {
                    SetRoundCounter(value);
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TimerState TimerState
        {
            get => _timerState;

            set
            {
                if (_timerState == value)
                {
                    return;
                }

                _timerState = value;
                if (InvokeRequired)
                {
                    Invoke(() => SetTimerState(value));
                }
                else
                {
                    SetTimerState(value);
                }
            }
        }

        private void SetElapsedDuration(TimeSpan value)
        {
            if (_activeProgressBar is null ||
                !_activeProgressBar.IsHandleCreated)
            {
                return;
            }

            _elapsedDuration = value;
            var elapsedSeconds = Math.Min(_elapsedDuration.TotalSeconds, _totalDuration.TotalSeconds);
            _activeProgressBar.Value = Convert.ToInt32(elapsedSeconds);
            _activeProgressBar.Text = $"{_elapsedDuration:mm\\:ss}";
        }

        private void SetTotalDuration(TimeSpan value)
        {
            if (_activeProgressBar is null ||
                !_activeProgressBar.IsHandleCreated)
            {
                return;
            }

            _totalDuration = value;
            _activeProgressBar.Maximum = Convert.ToInt32(value.TotalSeconds);
            _activeProgressBar.Text = $"{_elapsedDuration:mm\\:ss}";
        }

        private void SetTimerState(TimerState value)
        {
            switch (value)
            {
                case TimerState.Begin:
                case TimerState.Abandoned:
                    _activeProgressBar.Text = "__:__";
                    break;

                case TimerState.Focused:
                    _activeProgressBar.ForeColor = SystemColors.Highlight;
                    break;

                case TimerState.Interrupted:
                    _activeProgressBar.ForeColor = SystemColors.ControlDarkDark;
                    break;

                case TimerState.End:
                case TimerState.Finished:
                case TimerState.Refreshed:
                    break;

                case TimerState.Relaxed:
                case TimerState.Stopped:
                    _activeProgressBar.ForeColor = SystemColors.GradientActiveCaption;
                    break;
            }

            if (value == TimerState.Focused ||
                value == TimerState.Relaxed ||
                value == TimerState.Finished)
            {
                _ = TimerStateIcons.TryGetValue(value, out var _);
                
                _logger.Debug("Swapping icon resource to {To}", value);
            }

            if (TimerStateIcons.TryGetValue(value, out var stateIcon))
            {
                currentStateStatusLabel.Image = stateIcon;
            }
            else
            {
                currentStateStatusLabel.Image = null;
            }
        }

        private void SetRoundCounter(int value)
        {
            string message;

            if (value == 0)
            {
                message = string.Empty;
            }
            else
            {
                message = $"Round {value} of {GuiRunnerSettings.Default.MaximumRounds}";
            }

            currentPhaseStatusLabel.Text = message;
        }
    }
}