using System;

namespace CogniVision.Security
{
    /// <summary>SPEC.md section 17.5: "the service also refuses the action if called anyway
    /// (UI hiding alone is not security)." Thrown by every Step 15 data-management service
    /// method when Authorization.IsAllowed(role, action) returns false; callers (and tests)
    /// can rely on this one exception type rather than each service inventing its own.
    /// Every throw site is paired with an audit_event_action "authorization_denied" row by
    /// the caller, per "Every allowed or refused sensitive action is audit-logged."</summary>
    public sealed class AuthorizationDeniedException : Exception
    {
        public readonly SecureAction Action;
        public readonly Role Role;

        public AuthorizationDeniedException(Role role, SecureAction action)
            : base($"Role {role} is not authorized to perform {action}.")
        {
            Role = role;
            Action = action;
        }
    }
}
