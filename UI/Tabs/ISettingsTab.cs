namespace Mogmail.UI.Tabs;

public interface ISettingsTab
{
    string Name { get; }
    string Id { get; }
    void Draw();
}
