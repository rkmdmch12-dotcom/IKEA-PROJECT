namespace IKEA_PROJECT;

public partial class NewPage1 : ContentPage
{
    public NewPage1()
    {
        InitializeComponent();
    }

    private async void OnCitySelected_Clicked(object sender, EventArgs e)
    {
        if (sender is Button button && button.Text != null)
        {
            // מנקים את האמוג'י והמילה איקאה כדי לקבל רק את שם העיר הנקי
            string cityName = button.Text.Replace("📍", "").Replace("איקאה", "").Trim();

            // מעבר לעמוד המפה ושליחת שם העיר
            await Navigation.PushAsync(new MainPage(cityName));
        }
    }
}