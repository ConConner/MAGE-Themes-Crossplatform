namespace mage.Options;

/// <summary>Option page that (re)loads its controls from the settings every time it is shown.</summary>
public interface IReloadablePage
{
    public void LoadPage();
}
