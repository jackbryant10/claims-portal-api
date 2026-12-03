namespace RoofingCRM.Auth;

/// <summary>
/// Lets a signed-in user whose token has no valid role (someone who just signed up and has not
/// redeemed their invite yet) reach this endpoint. Everywhere else <see cref="CurrentUserMiddleware"/>
/// answers 403 for them. On such a request there is no <see cref="CurrentUser"/>: read the "sub"
/// claim directly. Use only for the invite lookup and redeem steps.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AllowUnprovisionedUserAttribute : Attribute;
