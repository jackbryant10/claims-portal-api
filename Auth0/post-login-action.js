/**
 * Auth0 post-login Action: puts the user's role and company into the access token.
 *
 * The API reads these claims (see Auth0Options in RoofingCRM/Auth/AuthOptions.cs). The values come
 * from app_metadata, which the API writes when someone redeems an invite (POST /api/invites/redeem).
 * Someone who has signed up but not redeemed an invite yet gets no role claim, and the API only lets
 * them call the redeem endpoint.
 *
 * Setup (Auth0 dashboard):
 *   Actions > Library > Create Action > "Roofing claims token", trigger "Login / Post Login".
 *   Paste this file. Add a secret CLAIM_NAMESPACE equal to the API's Auth0:ClaimNamespace
 *   (e.g. https://roofing-claims.dev). Deploy, then add it to Actions > Triggers > post-login.
 *
 * This file is the source of truth: change it here, then paste it into Auth0 again.
 */
exports.onExecutePostLogin = async (event, api) => {
  const ns = (event.secrets.CLAIM_NAMESPACE || '').replace(/\/+$/, '');
  if (!ns) {
    throw new Error('CLAIM_NAMESPACE secret is not set on the Roofing claims Action.');
  }

  const meta = event.user.app_metadata || {};

  if (meta.role) {
    api.accessToken.setCustomClaim(`${ns}/role`, meta.role);
  }
  if (meta.contractorId !== undefined && meta.contractorId !== null) {
    api.accessToken.setCustomClaim(`${ns}/contractorId`, meta.contractorId);
  }

  // Access tokens don't carry email/name by default; the API shows them and mirrors them in dbo.AppUser.
  if (event.user.email) {
    api.accessToken.setCustomClaim(`${ns}/email`, event.user.email);
  }
  if (event.user.name) {
    api.accessToken.setCustomClaim(`${ns}/name`, event.user.name);
  }
};
