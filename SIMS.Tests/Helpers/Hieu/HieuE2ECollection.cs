namespace SIMS.Tests.Helpers.Hieu;

/// <summary>Các test E2E của Hiếu dùng chung 1 server Kestrel + 1 trình duyệt, chạy tuần tự.</summary>
[CollectionDefinition(Name)]
public sealed class HieuE2ECollection : ICollectionFixture<HieuE2EFixture>
{
    public const string Name = "Hieu E2E";
}
