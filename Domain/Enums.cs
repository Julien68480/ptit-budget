namespace Domain;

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

public enum StatutAchat
{
    EnAttenteDeValidation,
    Validee,
    Refusee
}

public enum Role
{
    Enfant,
    Parent
}

public enum FrequenceReinitialisationStock
{
    Hebdomadaire,
    Mensuelle,
    Illimitee
}

public enum StatutRealisation
{
    DeclareeFaite,
    Validee,
    Refusee
}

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