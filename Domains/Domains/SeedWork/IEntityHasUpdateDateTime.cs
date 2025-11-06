namespace Domains.SeedWork
{
    public interface IEntityHasUpdateDateTime
    {
        System.DateTime UpdateDateTime { get; }

        void SetUpdateDateTime();
    }
}
