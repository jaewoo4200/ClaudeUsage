using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using ButtonBase = System.Windows.Controls.Primitives.ButtonBase;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Two small arrows that change a whole number. It is a range control, so screen readers can read
/// and set the value, and the arrow keys work.
/// </summary>
[TemplatePart(Name = IncreasePart, Type = typeof(ButtonBase))]
[TemplatePart(Name = DecreasePart, Type = typeof(ButtonBase))]
public sealed class ConnectionStepper : RangeBase
{
    private const string IncreasePart = "PART_Increase";
    private const string DecreasePart = "PART_Decrease";

    private ButtonBase? _increase;
    private ButtonBase? _decrease;

    public ConnectionStepper()
    {
        SmallChange = 1;
        LargeChange = 1;
        Focusable = true;
    }

    public override void OnApplyTemplate()
    {
        if (_increase is not null)
        {
            _increase.Click -= OnIncrease;
        }

        if (_decrease is not null)
        {
            _decrease.Click -= OnDecrease;
        }

        base.OnApplyTemplate();
        _increase = GetTemplateChild(IncreasePart) as ButtonBase;
        _decrease = GetTemplateChild(DecreasePart) as ButtonBase;
        if (_increase is not null)
        {
            _increase.Click += OnIncrease;
        }

        if (_decrease is not null)
        {
            _decrease.Click += OnDecrease;
        }

        UpdateLimits();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new StepperAutomationPeer(this);

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        UpdateLimits();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var step = e.Key switch
        {
            Key.Up or Key.Right => 1,
            Key.Down or Key.Left => -1,
            _ => 0,
        };
        if (step != 0)
        {
            Step(step);
            e.Handled = true;
        }
    }

    private void OnIncrease(object sender, RoutedEventArgs e) => Step(1);

    private void OnDecrease(object sender, RoutedEventArgs e) => Step(-1);

    private void Step(int direction) =>
        SetCurrentValue(ValueProperty, Math.Clamp(Value + (direction * SmallChange), Minimum, Maximum));

    private void UpdateLimits()
    {
        if (_increase is not null)
        {
            _increase.IsEnabled = Value < Maximum;
        }

        if (_decrease is not null)
        {
            _decrease.IsEnabled = Value > Minimum;
        }
    }

    private sealed class StepperAutomationPeer(ConnectionStepper owner) : RangeBaseAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Spinner;

        protected override string GetClassNameCore() => nameof(ConnectionStepper);
    }
}
