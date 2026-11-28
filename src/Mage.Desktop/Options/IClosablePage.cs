namespace mage.Options;

/// <summary>Option page that has to do something when the options dialog closes or switches away from it.</summary>
public interface IClosablePage
{
    public void ClosedPage();
}
