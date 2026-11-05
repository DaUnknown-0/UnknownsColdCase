// Unknown's Cold Case - Copyright (C) 2026 DaUnknown-0
// Licensed under GPL-3.0-or-later. See LICENSE for details.
//
// Pakete, die Cold Case aus dem Asset-Repo laedt (ColdCaseAssets), mit Groesse und SHA-256.
// Solange Cold Case privat ist, gibt es kein Asset-Repo: die Liste ist leer und alle Bilder sind eingebettet.
// Spaeter erzeugt ein build_assets_repo.py (Vorlage in Unknown's Halloween) diese Datei.

namespace UnknownsColdCase;

internal static class ColdCaseAssetCatalog
{
    public const string Tag = "none";

    public static readonly (string Name, long Size, string Sha256)[] Files =
    {
    };
}
