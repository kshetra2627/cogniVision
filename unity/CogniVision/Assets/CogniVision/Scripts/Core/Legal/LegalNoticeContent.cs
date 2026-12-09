using System.Collections.Generic;
using CogniVision.Core.Strings;

namespace CogniVision.Core.Legal
{
    /// <summary>SPEC.md section 14.6: "Privacy notice and terms of use are in-app screens
    /// reachable from Login and Settings -> About". Builds the exact ordered list of
    /// paragraphs a Privacy or Terms screen shows, as plain data (no Unity engine
    /// dependency, no scene) so it is fully unit-testable now and just needs a clinician
    /// bento-grid view bound to it once the Login/Settings screens exist (SPEC section 13.4 --
    /// not yet built on this branch; see docs/step_reports/step_20_partial.md "What I did
    /// NOT build"). Every paragraph comes from a StringTable template, never a literal
    /// in this file (SPEC 0.3 no-hardcoding rule).</summary>
    public static class LegalNoticeContent
    {
        public sealed class Notice
        {
            public string Title;
            public string VersionDate;
            public List<string> Paragraphs = new List<string>();
        }

        private static string ContactParagraph(StringTable strings, ClinicianContact contact, string introKey, string notConfiguredKey)
        {
            if (!contact.IsConfigured)
            {
                return strings.Render(notConfiguredKey);
            }
            return strings.Render(introKey, new Dictionary<string, object>
            {
                ["organisation_name"] = contact.OrganisationName,
                ["contact_name"] = contact.ContactName,
                ["email"] = contact.Email,
                ["phone"] = contact.Phone,
            });
        }

        /// <summary>SPEC 14.6 Privacy notice content: what is stored, where, who can see it,
        /// retention, how to delete it, the non-diagnostic disclaimer, that consent is the
        /// adult patient's own, and the clinician contact.</summary>
        public static Notice BuildPrivacyNotice(StringTable strings, ClinicianContact contact, string version, string date)
        {
            var values = new Dictionary<string, object> { ["version"] = version, ["date"] = date };
            return new Notice
            {
                Title = strings.Render("privacy.title"),
                VersionDate = strings.Render("privacy.version_date", values),
                Paragraphs = new List<string>
                {
                    strings.Render("privacy.intro"),
                    strings.Render("privacy.data_stored"),
                    strings.Render("privacy.data_location"),
                    strings.Render("privacy.who_can_see"),
                    strings.Render("privacy.retention"),
                    strings.Render("privacy.how_to_delete"),
                    strings.Render("privacy.non_diagnostic_disclaimer"),
                    strings.Render("privacy.consent_is_patients_own"),
                    ContactParagraph(strings, contact, "privacy.contact_intro", "privacy.contact_not_configured"),
                },
            };
        }

        /// <summary>SPEC 14.6 Terms of use content.</summary>
        public static Notice BuildTermsOfUse(StringTable strings, ClinicianContact contact, string version, string date)
        {
            var values = new Dictionary<string, object> { ["version"] = version, ["date"] = date };
            return new Notice
            {
                Title = strings.Render("terms.title"),
                VersionDate = strings.Render("terms.version_date", values),
                Paragraphs = new List<string>
                {
                    strings.Render("terms.intro"),
                    strings.Render("terms.acceptable_use"),
                    strings.Render("terms.non_diagnostic_disclaimer"),
                    strings.Render("terms.consent_is_patients_own"),
                    strings.Render("terms.data_handling_reference"),
                    ContactParagraph(strings, contact, "terms.contact_intro", "terms.contact_not_configured"),
                },
            };
        }
    }
}
