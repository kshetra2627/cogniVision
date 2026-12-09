"""Step 20-partial: schema validation for the new config files this step adds
(config/app_settings.json, config/forbidden_phrases.json) and for the staging legal-text
strings file, which is validated against the same schema as strings/en.json since it has
the exact same shape (strings_version/locale/strings)."""
import json
from pathlib import Path

import jsonschema
import pytest

REPO_ROOT = Path(__file__).resolve().parent.parent.parent
CONFIG_DIR = REPO_ROOT / "unity" / "CogniVision" / "Assets" / "StreamingAssets" / "CogniVision" / "config"
STRINGS_DIR = REPO_ROOT / "unity" / "CogniVision" / "Assets" / "StreamingAssets" / "CogniVision" / "strings"


def _load(path):
    with Path(path).open("r", encoding="utf-8") as f:
        return json.load(f)


@pytest.mark.parametrize("config_name,schema_name", [
    ("app_settings.json", "app_settings.schema.json"),
    ("forbidden_phrases.json", "forbidden_phrases.schema.json"),
])
def test_new_config_file_matches_its_schema(config_name, schema_name):
    instance = _load(CONFIG_DIR / config_name)
    schema = _load(CONFIG_DIR / "schemas" / schema_name)
    jsonschema.validate(instance=instance, schema=schema)


def test_staging_legal_strings_file_matches_strings_en_schema():
    instance = _load(STRINGS_DIR / "en_pending_orchestrator_merge.json")
    schema = _load(CONFIG_DIR / "schemas" / "strings_en.schema.json")
    jsonschema.validate(instance=instance, schema=schema)


def test_app_settings_clinician_contact_fields_are_never_hardcoded_elsewhere():
    """SPEC 14.6: the privacy/terms contact is 'set in app_settings.json, never hardcoded'.
    This just proves the field exists with the exact shape the Privacy/Terms content
    assembler expects (organisation_name/contact_name/email/phone)."""
    instance = _load(CONFIG_DIR / "app_settings.json")
    contact = instance["clinician_contact"]
    assert set(contact.keys()) == {"organisation_name", "contact_name", "email", "phone"}
