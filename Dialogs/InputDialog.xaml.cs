using System.Windows;
using System.Windows.Input;

namespace QuickFolder.Dialogs;

public partial class InputDialog : Window
{
    public string ResultText { get; private set; } = "";

    public InputDialog(string prompt, string initialValue = "")
    {
        InitializeComponent();
        PromptText.Text = prompt;
        InputBox.Text = initialValue;
        Loaded += (_, _) =>
        {
            InputBox.Focus();
            InputBox.SelectAll();
        };
    }

    private void InputBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Accept();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => Accept();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Accept()
    {
        ResultText = InputBox.Text.Trim();
        DialogResult = !string.IsNullOrEmpty(ResultText);
        Close();
    }
}
