using CogniVision.Core.Json;

namespace CogniVision.Core.Legal
{
    /// <summary>SPEC.md section 14.6: "the contact for the responsible clinician or
    /// organisation (set in app_settings.json, never hardcoded)". Mirrors
    /// config/app_settings.json's clinician_contact object exactly.</summary>
    public sealed class ClinicianContact
    {
        public string OrganisationName;
        public string ContactName;
        public string Email;
        public string Phone;

        /// <summary>True when every field is blank -- the installing clinic has not filled
        /// this in yet. The Privacy/Terms screens must show a clinician-visible placeholder
        /// notice in this case, never a blank contact line (SPEC 14.6 "no placeholder text" /
        /// "no fake data" read together with "never hardcoded"; a silently blank field is as
        /// wrong as inventing one).</summary>
        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(OrganisationName) || !string.IsNullOrWhiteSpace(ContactName) ||
            !string.IsNullOrWhiteSpace(Email) || !string.IsNullOrWhiteSpace(Phone);

        /// <summary>Mirrors app_settings.json's clinician_contact object exactly.</summary>
        public static ClinicianContact FromJson(JsonValue clinicianContactJson)
        {
            var obj = clinicianContactJson.AsObject();
            return new ClinicianContact
            {
                OrganisationName = obj["organisation_name"].AsString(),
                ContactName = obj["contact_name"].AsString(),
                Email = obj["email"].AsString(),
                Phone = obj["phone"].AsString(),
            };
        }
    }
}
