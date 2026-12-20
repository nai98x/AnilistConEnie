using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace AnilistConEnie.Bot.Services.State;

public record PermanentUsername(string Username, string? NicknameAnterior);

public class PermanentUsernameState
{
    private readonly ConcurrentDictionary<ulong, PermanentUsername> _permanentUsernames = new();

    // Al pisar uno ya forzado se conserva el nickname que tenía antes del primero.
    public void SetPermanentUsername(ulong userId, string username, string? nicknameActual) =>
        _permanentUsernames.AddOrUpdate(userId,
            _ => new PermanentUsername(username, nicknameActual),
            (_, actual) => actual with { Username = username });

    public IReadOnlyDictionary<ulong, PermanentUsername> GetPermanentUsernames() => _permanentUsernames;

    public bool TryRemovePermanentUsername(ulong userId, [MaybeNullWhen(false)] out PermanentUsername permanentUsername) =>
        _permanentUsernames.TryRemove(userId, out permanentUsername);
}
