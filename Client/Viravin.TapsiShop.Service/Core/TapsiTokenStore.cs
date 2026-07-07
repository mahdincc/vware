namespace Viravin.TapsiShop.Service.Core
{
    public sealed class TapsiTokenSnapshot
    {
        public string Token { get; init; } = string.Empty;

        public DateTimeOffset? ExpiresAt { get; init; }
    }

    public interface ITapsiTokenStore
    {
        bool TryLoad(out TapsiTokenSnapshot snapshot);

        void Save(TapsiTokenSnapshot snapshot);
    }

    public sealed class NullTapsiTokenStore : ITapsiTokenStore
    {
        public bool TryLoad(out TapsiTokenSnapshot snapshot)
        {
            snapshot = new TapsiTokenSnapshot();
            return false;
        }

        public void Save(TapsiTokenSnapshot snapshot)
        {
        }
    }
}
