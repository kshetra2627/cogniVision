using System.Collections.Generic;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;
using CogniVision.Core.Legal;
using CogniVision.Security;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 14.6: "the contact for the responsible clinician or
    /// organisation (set in app_settings.json, never hardcoded)". HUMAN_CHECKS 2026-12-19:
    /// "clinician contact details must be editable by an admin somewhere obvious" -- there
    /// was previously no way to change this short of hand-editing app_settings.json on disk.
    /// app_settings.json is read directly from StreamingAssets at every launch
    /// (ClinicianAppController.Start), not copied into &lt;data_dir&gt;/config/ and
    /// hash-tracked the way assessment_laptop.json etc. are (ProtectedConfigLoader) -- so
    /// this writes the same file it was read from, in place, re-serialized with only
    /// clinician_contact replaced and every other field preserved byte-for-byte equivalent.
    /// Gated through Authorization's existing ApproveConfigFile action (the closest existing
    /// SPEC 17.5 action to "editing a settings file"; there is no SPEC-named action more
    /// specific than that for this one field group).</summary>
    public static class ClinicianContactSettingsService
    {
        public static ClinicianContact UpdateClinicianContact(
            SqliteConnection connection, string appSettingsFilePath,
            string organisationName, string contactName, string email, string phone,
            Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(connection, role, SecureAction.ApproveConfigFile, actor, nowUtcMs, "config", "app_settings.json");

            var root = JsonValue.Parse(File.ReadAllText(appSettingsFilePath, Encoding.UTF8));
            var updatedContact = new Dictionary<string, JsonValue>
            {
                ["organisation_name"] = JsonValue.Of(organisationName ?? string.Empty),
                ["contact_name"] = JsonValue.Of(contactName ?? string.Empty),
                ["email"] = JsonValue.Of(email ?? string.Empty),
                ["phone"] = JsonValue.Of(phone ?? string.Empty),
            };

            var updatedRoot = new Dictionary<string, JsonValue>();
            foreach (var kvp in root.AsObject())
            {
                updatedRoot[kvp.Key] = kvp.Key == "clinician_contact" ? JsonValue.OfObject(updatedContact) : kvp.Value;
            }

            File.WriteAllText(appSettingsFilePath, JsonValue.OfObject(updatedRoot).Serialize(pretty: true), Encoding.UTF8);

            return new ClinicianContact
            {
                OrganisationName = organisationName,
                ContactName = contactName,
                Email = email,
                Phone = phone,
            };
        }
    }
}
