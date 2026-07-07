namespace Domains.Enums
{
    public enum CrawlErrorType : int
    {
        None = 0,
        Network = 1,
        Http = 2,
        Parse = 3,
        Blocked = 4,
        Timeout = 5,
        Unknown = 6
    }
}
