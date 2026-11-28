using Avalonia.Interactivity;
using mage.Platform;
using mage.UI;

namespace mage;

/// <summary>Port of <c>mage/Dialogs/FormEditDoorPresets.cs</c>: picks an exit distance preset (one or two tiles in either direction).</summary>
public partial class FormEditDoorPresets : MageDialog
{
    public byte Result { get; private set; }

    public FormEditDoorPresets() : this(true) { }   // XAML loader

    public FormEditDoorPresets(bool isX)
    {
        InitializeComponent();

        if (isX)
        {
            button_y1.IsEnabled = false;
            button_y2.IsEnabled = false;
            button_y_n1.IsEnabled = false;
            button_y_n2.IsEnabled = false;
        }
        else
        {
            button_x1.IsEnabled = false;
            button_x2.IsEnabled = false;
            button_x_n1.IsEnabled = false;
            button_x_n2.IsEnabled = false;
        }
    }

    private void button_x1_Click(object sender, RoutedEventArgs e) { Result = 0x10; clickedButton(); }
    private void button_x2_Click(object sender, RoutedEventArgs e) { Result = 0x20; clickedButton(); }
    private void button_x_n1_Click(object sender, RoutedEventArgs e) { Result = 0xF0; clickedButton(); }
    private void button_x_n2_Click(object sender, RoutedEventArgs e) { Result = 0xE0; clickedButton(); }
    // PORT-NOTE: the original Y buttons share the X handlers' values (the designer wired all of them to the same four handlers)
    private void button_y1_Click(object sender, RoutedEventArgs e) => button_x1_Click(sender, e);
    private void button_y2_Click(object sender, RoutedEventArgs e) => button_x2_Click(sender, e);
    private void button_y_n1_Click(object sender, RoutedEventArgs e) => button_x_n1_Click(sender, e);
    private void button_y_n2_Click(object sender, RoutedEventArgs e) => button_x_n2_Click(sender, e);

    private void clickedButton()
    {
        DialogResult = DialogResult.OK;
    }
}
