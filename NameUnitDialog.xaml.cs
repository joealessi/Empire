using System.Windows;
using System.Windows.Input;

namespace EmpireGame
{
    /// <summary>
    /// Asked at every promotion of one of the player's units, Veteran and Elite alike (the user's choice): "Your
    /// Army has been promoted to Veteran. Name it:", with its current name filled in, or a suggestion if it has none
    /// (Services/UnitNames.Suggest). Skip, Escape or closing it keeps the unit as it is.
    /// </summary>
    public partial class NameUnitDialog : Window
    {
        /// <summary>The name chosen, or null to keep the current one.</summary>
        public string? ChosenName { get; private set; }

        internal NameUnitDialog(Unit unit, string rank, string offered)
        {
            InitializeComponent();

            string type = System.Text.RegularExpressions.Regex.Replace(unit.GetName(), "(?<=[a-z])(?=[A-Z])", " ");
            MessageText.Text = string.IsNullOrWhiteSpace(unit.Designation)
                ? $"Your {type} has been promoted to {rank}. Name it:"
                : $"Your {type}, {unit.Designation}, has been promoted to {rank}. Keep its name, or give it a new one:";
            NameBox.Text = offered;

            Loaded += (s, e) => { NameBox.Focus(); NameBox.SelectAll(); };
            KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) Accept();
                if (e.Key == Key.Escape) Close();
            };
        }

        /// <summary>Asks; returns the name to give the unit, or null when the player skips.</summary>
        public static string? Ask(Window owner, Unit unit, string rank, string offered)
        {
            var dialog = new NameUnitDialog(unit, rank, offered) { Owner = owner };
            dialog.ShowDialog();
            return dialog.ChosenName;
        }

        // An emptied box is taken as Skip: a unit is never left with a blank name, and Skip is the way to leave
        // it unnamed
        private void Accept()
        {
            string name = NameBox.Text.Trim();
            ChosenName = name.Length > 0 ? name : null;
            Close();
        }

        private void NameButton_Click(object sender, RoutedEventArgs e) => Accept();

        private void SkipButton_Click(object sender, RoutedEventArgs e) => Close();

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }
    }
}
