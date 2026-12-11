namespace Identity.Kyc.Application.Tests;

internal sealed class FakeRefreshTokenProtector : IRefreshTokenProtector
{
    private readonly Queue<RefreshTokenMaterial> _pendingMaterials = new();

    public int CreateCount { get; private set; }

    public void Enqueue(string rawToken) =>
        _pendingMaterials.Enqueue(new RefreshTokenMaterial(rawToken, TestTokens.Sha256Hex(rawToken)));

    public RefreshTokenMaterial Create()
    {
        CreateCount++;
        if (_pendingMaterials.Count == 0)
        {
            throw new InvalidOperationException("No hay material de refresh token preparado en el fake.");
        }

        return _pendingMaterials.Dequeue();
    }

    public string HashRawToken(string rawToken) => TestTokens.Sha256Hex(rawToken);
}
