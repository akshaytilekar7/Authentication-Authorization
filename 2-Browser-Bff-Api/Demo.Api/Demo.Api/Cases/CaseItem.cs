namespace Demo.Api.Cases;

public sealed record CaseItem(Guid Id, string OwnerId, string Title, DateTimeOffset CreatedAt);

public sealed record CreateCaseRequest(string Title);
