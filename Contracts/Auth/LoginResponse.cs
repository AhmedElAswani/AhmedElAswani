namespace MediTrack.Api.Contracts.Auth;

public record LoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    string RefreshToken,
    int RefreshExpiresIn);
