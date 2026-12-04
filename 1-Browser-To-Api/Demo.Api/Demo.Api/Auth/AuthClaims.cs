namespace Demo.Api.Auth;

public static class AuthClaims
{
    public const string UserId = "ec_user_id";
    public const string Scope = "ec_scope";
    public const string Role = "ec_role";
}

public static class AuthPolicies
{
    public const string CaseRead = "CaseRead";
    public const string CaseWrite = "CaseWrite";
    public const string CaseOwner = "CaseOwner";
    public const string AdminOnly = "AdminOnly";
}
