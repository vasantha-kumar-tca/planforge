using ReqMapper.Application.Models.WhatIf;

namespace ReqMapper.Api.Endpoints.Plans;

/// <summary>The body of a What-If check or apply: the changes the client holds. A missing list is passed on as null, which the use case rejects.</summary>
internal sealed record WhatIfChangesRequest(IReadOnlyList<WhatIfChangeRequest?>? Changes);
