using RoofingCRM.Auth;
using RoofingCRM.DataLayer;
using RoofingCRM.DataLayer.Repository;

namespace RoofingCRM.Tests;

/// <summary>How a signed-in user turns into the scope every repository call carries.</summary>
public sealed class AccessScopeTests
{
    private static CurrentUser User(string role, int? contractorId = null) =>
        new(UserId: 42, AuthId: "test|x", Role: role, ContractorId: contractorId, Email: null, DisplayName: null);

    [Fact]
    public void Contractor_is_scoped_to_their_company() =>
        Assert.Equal(new AccessScope(ContractorId: 7, TeamScopeUserId: null), User(Roles.Contractor, 7).Access);

    [Fact]
    public void Reviewer_is_scoped_to_the_companies_they_manage() =>
        Assert.Equal(new AccessScope(ContractorId: null, TeamScopeUserId: 42), User(Roles.Reviewer).Access);

    [Fact]
    public void Admin_is_unrestricted() =>
        Assert.Equal(AccessScope.Unrestricted, User(Roles.Admin).Access);

    [Fact]
    public void Unknown_role_throws_instead_of_falling_back_to_unrestricted() =>
        Assert.Throws<InvalidOperationException>(() => User("Auditor").Access);

    [Fact]
    public void Team_only_procs_reject_a_contractor_scope() =>
        Assert.Throws<InvalidOperationException>(() => Utils.TeamScopeParam(AccessScope.ForContractor(7)));
}
