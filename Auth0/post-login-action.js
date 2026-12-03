/**
 * Auth0 post-login Action: puts the user's role and company into the tokens.
 * This is the copy deployed in the Auth0 tenant (Actions > Library); keep the two in sync.
 *
 * The API reads these claims from the access token (see Auth0Options in RoofingCRM/Auth/AuthOptions.cs).
 * The values come from app_metadata, which the API writes when someone redeems an invite
 * (POST /api/invites/redeem). Someone who has signed up but not redeemed an invite yet gets no role
 * claim, and the API only lets them call the redeem endpoint.
 *
 * Setup: Actions > Library > Create Action (trigger "Login / Post Login"), paste this file, Deploy,
 * then add it to Actions > Triggers > post-login.
 */
exports.onExecutePostLogin = async (event, api) => {
  const ns = 'https://roofing-claims.dev';   // must equal Auth0:ClaimNamespace in the API
  const { role, contractorId } = event.user.app_metadata || {};

  const set = (k, v) => {
    if (v === undefined || v === null) return;
    api.accessToken.setCustomClaim(`${ns}/${k}`, v);
    api.idToken.setCustomClaim(`${ns}/${k}`, v);
  };

  set('role', role);
  set('contractorId', contractorId);
  set('email', event.user.email);
  set('name', event.user.name);
};
