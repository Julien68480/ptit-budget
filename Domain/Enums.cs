namespace Domain;

// ===== Utilisateurs =====
public enum Role
{
    Enfant,
    Parent
}

// ===== Tâches =====
public enum TypeTache
{
    Individuelle,
    Commune
}

public enum StatutTache
{
    Disponible,
    Verrouillee,
    Desactivee
}

public enum FrequenceReinitialisationTache
{
    Quotidienne,
    Hebdomadaire
}

public enum StatutRealisation
{
    DeclareeFaite,
    Validee,
    Refusee
}

// ===== Récompenses =====
public enum TypeRecompense
{
    Individuelle,
    Commune
}

public enum StatutRecompense
{
    Disponible,
    Verrouillee,
    Desactivee
}

public enum FrequenceReinitialisationStock
{
    Hebdomadaire,
    Mensuelle,
    Illimitee
}

public enum StatutAchat
{
    EnAttenteDeValidation,
    Validee,
    Refusee
}