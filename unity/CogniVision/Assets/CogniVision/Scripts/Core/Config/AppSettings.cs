using CogniVision.Core.Json;
using CogniVision.Core.Legal;

namespace CogniVision.Core.Config
{
    /// <summary>SPEC.md section 17.8 "protected files" / config/app_settings.json: the one
    /// place this file's whole shape is parsed, so every reader (idle lock, logging, legal
    /// contact text) agrees on the same values rather than each re-parsing the file its own
    /// way.</summary>
    public sealed class AppSettings
    {
        public string AppSettingsVersion;
        public string DataFolderName;
        public string LogLevel;
        public int IdleLockMinutes;
        public ClinicianContact ClinicianContact;

        public static AppSettings FromJson(JsonValue root)
        {
            var contactJson = root.AsObject()["clinician_contact"].AsObject();
            return new AppSettings
            {
                AppSettingsVersion = root.AsObject()["app_settings_version"].AsString(),
                DataFolderName = root.AsObject()["data_folder_name"].AsString(),
                LogLevel = root.AsObject()["log_level"].AsString(),
                IdleLockMinutes = (int)root.AsObject()["idle_lock_minutes"].AsNumber(),
                ClinicianContact = new ClinicianContact
                {
                    OrganisationName = contactJson["organisation_name"].AsString(),
                    ContactName = contactJson["contact_name"].AsString(),
                    Email = contactJson["email"].AsString(),
                    Phone = contactJson["phone"].AsString(),
                },
            };
        }
    }
}
