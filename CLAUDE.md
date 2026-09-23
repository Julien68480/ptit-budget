# CLAUDE.md — ptit-budget

Fichier de contexte lu automatiquement par Claude Code dans ce dépôt. Il décrit le projet, son état actuel et les commandes utiles, pour ne pas avoir à re-expliquer le contexte à chaque session.

## 1. Le projet

Application de gamification familiale : les enfants déclarent des tâches réalisées, les parents les valident et créditent des points, échangeables contre des récompenses dont le prix varie selon l'offre et la demande (bourse dynamique).

- Projet réalisé en solo par Julien Simon, dans le cadre du fil rouge 4.0.3 (UHA 4.0).
- Échéance : fin octobre 2026.
- Acteurs : **Enfant** (profils génériques Enfant A / Enfant B) et **Parent** (validation, régulation).

## 2. Périmètre MVP (strict)

Le MVP est limité à 2 User Stories. Pas d'achats groupés, pas d'interface adaptée aux tout-petits, pas d'interface d'administration CRUD (tâches/récompenses configurées directement en base pour cette version).

### US1 — Déclaration et validation d'une tâche

- *Enfant* : je déclare qu'une tâche est réalisée, pour soumettre sa validation à mes parents et accumuler des points.
- *Parent* : je valide l'exécution d'une tâche déclarée et j'attribue un éventuel bonus, pour créditer le solde de l'enfant de manière sécurisée.

Règles :
- Statuts : `Disponible` → `Déclarée faite` (action Enfant) → `Validée` (action Parent, gains crédités). Une tâche `Validée` n'est plus modifiable.
- Portée : `Individuelle` (assignée à un enfant) ou `Commune` (premier arrivé, premier servi — se verrouille pour les autres enfants jusqu'à réinitialisation).
- Bonus parental ponctuel : +5 à +20 points au moment de la validation, ajouté au gain de base.
- Une tâche ayant atteint son nombre maximal d'exécutions pour la période passe automatiquement en `Désactivée` jusqu'à réinitialisation manuelle par le parent.

Cas d'erreur (tests d'intégration, sans mock) :

| Cas | Comportement attendu |
| --- | --- |
| Tâche déjà validée, nouvelle tentative de déclaration | Rejet 404, « La tâche est déjà effectuée », aucun changement en BDD |
| Limite d'exécutions déjà atteinte | Rejet 402, « Limite déjà atteinte », aucun changement en BDD |
| Tâche commune déjà déclarée par un autre enfant | Rejet 409, « Cette tâche commune a déjà été déclarée réalisée », solde inchangé |

### US2 — Achat et délivrance d'une récompense

- *Enfant* : j'échange mes points contre une récompense disponible, à un prix qui s'adapte selon l'offre et la demande.
- *Parent* : je valide la délivrance de la récompense achetée et je peux réinitialiser manuellement les stocks.

Règles :
- Condition d'achat : `solde enfant >= prix courant` ET `stock > 0`.
- L'achat débite le solde et décrémente le stock immédiatement, mais reste en attente de délivrance jusqu'à validation du parent.
- Hausse de prix immédiatement après validation : `prix = MIN(prix_max, prix_actuel + Δ_hausse)`.
- Baisse de prix (routine batch quotidienne) pour toute récompense non achetée depuis `inactivity_delay_days` : `prix = MAX(prix_min, prix_actuel - Δ_baisse)`.
- Portée : `Individuelle` (prix/stock par enfant) ou `Commune` (l'achat par un enfant impacte prix et stock pour tous).

Cas d'erreur :

| Cas | Comportement attendu |
| --- | --- |
| Achat validé (nominal) | 200 OK, solde débité, stock décrémenté de 1, prix augmenté selon Δ_hausse |
| Solde insuffisant | 422, « Solde insuffisant pour cet achat. », aucun changement en BDD |
| Stock épuisé | 422, « Cette récompense est en rupture de stock pour la période actuelle. », aucun changement en BDD |
| Achat au prix plafond | 200 OK, le prix ne dépasse jamais prix_max |
| Routine de baisse d'inactivité | 200 OK, le prix ne descend jamais sous prix_min |

## 3. Modèle de données de référence

```
Task {
  id, title, description,
  target_type: CHILD_A | CHILD_B | COMMON,
  base_reward,
  frequency: DAILY | WEEKLY | ONE_TIME,
  max_executions_per_period,
  last_executed_at
}

Reward {
  id, title,
  target_type: INDIVIDUAL | COMMON,
  base_price, min_price, max_price,
  price_increase_rate, price_decrease_rate,
  inactivity_delay_days,
  stock_limit, stock_reset_period: WEEKLY | MONTHLY | INFINITE,
  current_price
}
```

## 4. Contraintes techniques imposées

- Backend API : REST en C# / .NET.
- Base de données distante : NoSQL, MongoDB (imposé).
- Base de données locale mobile : persistance embarquée, SQLite pressenti — **non confirmé**, voir section 8.
- Application mobile : React Native.
- Authentification : login (création de compte + connexion), routes sécurisées par token.
- Conteneurisation : Docker obligatoire pour le backend + MongoDB (2 services).
- CI/CD : pipeline GitLab, au minimum un stage BUILD ; TESTS et PUBLISH en option.
- Tests : tests d'intégration sans mock, un par critère d'acceptation, avec vérification de l'état final de la BDD.
- Qualité de code : règles de style intégrées à l'IDE, sauvegardées dans Git.

## 5. Architecture du dépôt

### Backend (.NET)

Clean Architecture, .NET 8, 4 projets référencés par `PtitBudget.sln`, à la racine du dépôt. C'est déjà l'équivalent d'une architecture hexagonale : `Domain` = cœur métier, `Application` = use cases/ports, `Infrastructure` + `Api` = adapters (sortie et entrée).

| Projet | Rôle |
| --- | --- |
| `Domain/` | Entités métier, logique pure (pas de dépendance externe) |
| `Application/` | Cas d'usage / orchestration (dépend de Domain) |
| `Infrastructure/` | Implémentations techniques — pour l'instant : connexion MongoDB (`DependencyInjection.cs`, lit `MONGODB_URI`) |
| `Api/` | Point d'entrée ASP.NET Core (minimal API), Swagger, health checks |

### Mobile (React Native) — à créer

Stack et tooling totalement différents du backend .NET : isolé dans un dossier `mobile/` à la racine du dépôt (même dépôt Git, un seul remote), pour ne pas mélanger la `.sln` et le tooling Metro/npm.

```
mobile/
├── src/
│   ├── domain/      # logique métier côté client si besoin (hexagonale légère)
│   ├── ports/        # interfaces vers l'API backend
│   └── adapters/     # appels HTTP, stockage local (SQLite/AsyncStorage)
```

Convention adoptée le 23/09/2026, pas encore appliquée (dossier `mobile/` inexistant à ce stade — voir section 6).

## 6. État actuel du dépôt (au 16/09/2026)

- Squelette Clean Architecture en place, mais `Domain`, `Application` et `Infrastructure` ne contiennent chacun qu'une classe `Class1` vide (template par défaut) : aucune entité métier (`Task`, `Reward`) n'est encore implémentée.
- `Infrastructure` ne fait pour l'instant que brancher Mongo (`IMongoClient` / `IMongoDatabase` en singleton) sur l'injection de dépendances.
- `Api` n'expose que l'endpoint de démo `/weatherforecast` (template par défaut) et `/health`.
- Dockerisation complète et fonctionnelle : `Dockerfile` (build multi-stage pour test/prod) + `Dockerfile.dev` (SDK + `dotnet watch`), `docker-compose.yml` (base commune) + overrides `dev`/`test`/`prod`, `Makefile` de raccourcis.
- Aucun projet de tests dans la solution pour l'instant.
- Aucun pipeline CI/CD trouvé dans le dépôt (pas de `.gitlab-ci.yml`).
- Aucun dossier frontend / mobile (React Native) présent — dépôt backend uniquement à ce stade. Convention de placement (`mobile/`) actée section 5, à créer.
- `README.md` présent mais vide.
- Authentification (login, token) pas encore implémentée.

## 7. Commandes

### En local, sans Docker

```bash
dotnet restore
dotnet build
dotnet run --project Api
```

Nécessite une variable d'environnement `MONGODB_URI` valide (l'app lève une exception au démarrage sinon) — le plus simple reste de lancer via Docker ci-dessous. Profils de lancement définis dans `Api/Properties/launchSettings.json` (`http` : http://localhost:5266, `https`, `IIS Express`).

### Avec Docker (recommandé — détail dans `DOCKER.md`)

1. Copier chaque `.env.<env>.example` vers `.env.<env>` et renseigner de vraies valeurs (fichiers `.env.<env>` jamais commités).
2. Dev (code monté en direct, rechargement automatique) :
   ```bash
   make up-dev     # ou : docker compose -f docker-compose.yml -f docker-compose.dev.yml --env-file .env.dev up --build
   make down-dev
   make logs-dev
   ```
3. Test (base Mongo `tmpfs`, vierge à chaque lancement) :
   ```bash
   make up-test
   make down-test
   ```
4. Prod (build figé, volume Mongo persistant) :
   ```bash
   make up-prod
   make down-prod   # ne jamais ajouter -v : supprimerait le volume mongo_prod
   make logs-prod
   ```

### Une fois l'API lancée

- Swagger (dev uniquement) : `/swagger`
- Health check : `/health`
- Requêtes d'exemple prêtes à l'emploi : `Api/back.http`

## 8. Conventions

- Réponses, commentaires de code et messages de commit en français, sauf éléments techniques universellement anglais (noms de variables, statuts d'API type `PENDING`/`VALIDATED`, mots-clés de langage).
- Style de code C# : voir `.editorconfig` (indentation 4 espaces, interfaces préfixées `I`, encodage utf-8-bom, fins de ligne LF).
- Une branche par tâche, nommée `FR403-X-Description` (X = numéro de ticket Jira), mergée vers `main` une fois validée.
- Branches de base : `develop` et `main` — seule `main` est présentée en soutenance.
- Dépôt distant : `ssh://git@git.uha4point0.fr:22222/UHA40/fil-rouge-2026/4.0.3/ptit-budget.git`

## 9. Points ouverts (ne pas trancher silencieusement)

- SQLite vs AsyncStorage pour la BDD locale mobile — pas encore tranché.
- Backlog Jira — pas encore peuplé.
- Pipeline GitLab CI — pas encore mis en place.
- Valeurs chiffrées du modèle économique (montants de base des tâches, Δ_hausse / Δ_baisse, `inactivity_delay_days`, `stock_limit`) — non encore définies.

## 10. Documentation

La documentation officielle du projet (cahier des charges, UML, etc.) vit sur Confluence, avec une nomenclature de pages stricte. Ce fichier ne s'y substitue pas ; il sert de mémo technique pour travailler dans ce dépôt.
