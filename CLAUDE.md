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
- **Statuts d'une tâche (décision du 06/10/2026)** — deux sens distincts :
  - `Verrouillee` = **limite d'exécutions atteinte** pour la période, posé **automatiquement** quand `execution_faite` atteint `execution_max` ;
  - `Desactivee` = tâche **mise hors saison par le parent, manuellement** (ex. tondre la pelouse en hiver) — sans lien avec le compteur. Pas de route dédiée dans le MVP (config directement en base, comme le reste du paramétrage).
- **Compteur `execution_faite`** : **incrémenté à la déclaration** par l'enfant (et non à la validation), pour empêcher un enfant de déclarer 50 fois une tâche avant que le parent ait validé ; **décrémenté si le parent refuse** la réalisation. La tâche reste `Disponible` tant que `execution_faite < execution_max` (un enfant peut déclarer plusieurs fois, ex. débarrasser la table 2 fois par jour, sans attendre la validation) et passe `Verrouillee` quand le compteur atteint la limite. Un refus qui fait repasser le compteur sous la limite remet une tâche `Verrouillee` en `Disponible` (une tâche `Desactivee` le reste). La réinitialisation périodique remet le compteur à 0 et `Verrouillee` → `Disponible`.
- **Clé d'idempotence (26/10/2026)** : `POST /tache/{id}/declarer` accepte un en-tête facultatif `Idempotency-Key` (8 à 64 caractères `[A-Za-z0-9-]`, sinon 400 « Clé d'idempotence invalide. »), généré par l'application pour chaque déclaration mise en file hors ligne. Stockée dans `realisations.cleIdempotence` (champ absent sans clé). Même clé renvoyée par le même enfant → 200 avec la réalisation déjà créée (statut actuel, même `Validee`), rien n'est recompté, même si la tâche est depuis `Verrouillee`. Condition « aucune réalisation de cet enfant avec cette clé » dans le `findOneAndUpdate` atomique, reconnaissance du renvoi au diagnostic.
- Réalisations : chaque déclaration crée une réalisation `DeclareeFaite` ; le Parent la passe à `Validee` (gains crédités, compteur inchangé) ou `Refusee` (compteur décrémenté, solde inchangé). Une réalisation validée n'est plus modifiable.
- Portée : `Individuelle` (assignée à un enfant, `enfant_id` renseigné — invisible pour les autres enfants) ou `Commune` (visible par tous les enfants ; **le compteur d'exécutions est partagé** entre les enfants : si A puis B déclarent une Commune limitée à 2, elle est verrouillée pour tous).
- Bonus parental ponctuel : **champ libre laissé au parent, entier entre 0 et 1000 (`Realisation.BonusMax`), absent = 0** — la contrainte initiale [5-20] a été abandonnée ; un bonus négatif ou supérieur à 1000 est refusé (400). Plafond ajouté le 26/10/2026 (retour de l'encadrant sur les grands montants) : évite le débordement d'un `int` et la faute de frappe.

**Convention des codes de retour (décision du 30/09/2026, toutes routes)** : 400 données invalides (id non `ObjectId`, body invalide) · 401 token absent/invalide · 403 mauvais rôle · **404** ressource inexistante ou non visible pour cet enfant · **409** conflit avec l'état actuel créé par **un autre** utilisateur ou une action précédente (tâche commune verrouillée, réalisation/achat déjà traité) · **422** règle métier non respectée (limite atteinte, tâche désactivée, solde insuffisant, rupture de stock…) · **500** erreur non prévue (ex. MongoDB injoignable), message neutre « Service momentanément indisponible, réessayez plus tard. » sans détail technique (ajouté le 08/10/2026, gestionnaire global `AddProblemDetails` + `UseExceptionHandler` dans `Program.cs`, test P-01). Erreurs au format `ProblemDetails`. Détail route par route : page Confluence **5 - API**.

Cas d'erreur (tests d'intégration, sans mock) — mécanisme de diagnostic acté : chaque action passe par un `findOneAndUpdate` atomique conditionnel unique ; en cas d'échec (`null`), un `findOne` de diagnostic séparé (lecture seule) détermine la cause précise :

| Cas | Comportement attendu |
| --- | --- |
| Tâche inexistante, ou Individuelle d'un autre enfant | 404, « Tâche introuvable », aucun changement en BDD |
| Tâche Individuelle `Verrouillee` (limite atteinte) | 422, « Limite déjà atteinte », aucun changement en BDD |
| Tâche Commune `Verrouillee` (limite partagée atteinte) | 409, « Cette tâche commune a déjà été déclarée réalisée », aucun changement en BDD |
| Tâche `Desactivee` (hors saison, par le parent) | 422, « Tâche indisponible pour le moment », aucun changement en BDD |
| Bonus négatif ou supérieur à 1000 à la validation | 400, aucun changement en BDD |
| Crédit qui ferait dépasser `int.MaxValue` au solde (26/10/2026) | 422, « Le solde de l'enfant dépasserait le maximum autorisé. », réalisation remise en attente |
| Réalisation déjà validée ou refusée (double validation) | 409, solde crédité une seule fois |

### US2 — Achat et délivrance d'une récompense

- *Enfant* : j'échange mes points contre une récompense disponible, à un prix qui s'adapte selon l'offre et la demande.
- *Parent* : je valide la délivrance de la récompense achetée et je peux réinitialiser manuellement les stocks.

Règles :
- Condition d'achat : `solde enfant >= prix courant` ET `stock > 0` (vérifié par la requête MongoDB elle-même, pas par une fonction dédiée).
- L'achat débite le solde et décrémente le stock **immédiatement, au moment de l'achat** (et non à la validation), pour qu'aucun achat suivant ne puisse s'appuyer sur un solde ou un stock déjà engagé. Le prix payé est figé dans `achats.prixPaye`. L'achat reste ensuite `EnAttenteDeValidation` jusqu'à la délivrance ; la validation ne touche ni au solde ni au stock.
- Prix modifié entre l'affichage et l'achat : l'enfant paie le prix courant au moment de l'achat — limite connue acceptée pour le MVP (page 6).
- Hausse de prix immédiatement après validation : `prix = MIN(prix_max, prix_actuel + taux_augmentation)` — **implémentée et testée** (voir section 6).
- Baisse de prix (routine batch quotidienne) pour toute récompense non achetée depuis `delai_inactivite_jours` : `prix = MAX(prix_min, prix_actuel - taux_diminution)` — **implémentée et testée** (voir section 6). Décisions du 08/10/2026 : déclenchée par une tâche de fond toutes les 24 h et à la demande par `POST /recompense/baisse-inactivite` ; inactivité = jamais achetée ou dernier achat (tout statut) d'au moins `delai_inactivite_jours` (Commune : tous enfants ; Individuelle : dernier achat de cet enfant, seule son entrée baisse) ; un cran par passage jusqu'au plancher ; seules les récompenses/entrées `Disponible` sont concernées.
- Portée : `Individuelle` (prix/stock par enfant, sous-documents `parEnfant`) ou `Commune` (prix/stock à la racine, l'achat par un enfant impacte tous les enfants). Même mécanisme de diagnostic post-échec (404/409/422) que pour les tâches.

Cas d'erreur :

| Cas | Comportement attendu |
| --- | --- |
| Achat (nominal) | 200 OK, solde débité du prix courant, stock décrémenté de 1, achat `EnAttenteDeValidation` |
| Validation de l'achat par le parent | 200 OK, achat `Validee`, prix augmenté selon taux_augmentation, solde et stock inchangés |
| Récompense inexistante, ou Individuelle sans entrée pour cet enfant | 404, aucun changement en BDD |
| Récompense désactivée | 422, « Récompense indisponible », aucun changement en BDD |
| Solde insuffisant | 422, « Solde insuffisant pour cet achat. », aucun changement en BDD |
| Stock épuisé | 422, « Cette récompense est en rupture de stock pour la période actuelle. », état final inchangé (solde débité puis remboursé) |
| Récompense déjà en cours d'achat par un autre enfant | 409, état final inchangé (solde débité puis remboursé) |
| Récompense Individuelle dont l'enfant a déjà un achat en attente (décision du 08/10/2026) | 409, « Un achat de cette récompense est déjà en attente de validation. », état final inchangé (solde débité puis remboursé) |
| Achat déjà validé ou refusé (double validation) | 409, prix augmenté une seule fois |
| Achat au prix plafond | 200 OK, le prix ne dépasse jamais prix_max |
| Routine de baisse d'inactivité | 200 OK, le prix ne descend jamais sous prix_min |

## 3. Modèle de données de référence

Source de vérité : page Confluence **6 - BDD** (révision du 28/09/2026). Suite au retour de l'encadrant (ancien schéma à 7 collections jugé trop fragmenté), le schéma est regroupé en **3 collections** : `utilisateurs`, `taches`, `recompenses`. Critère embarquer/référencer : données lues ensemble, volume borné, modifiées atomiquement ensemble → embarqué (MongoDB garantit l'atomicité à l'échelle d'un document).

Résumé des entités C# implémentées dans `Domain/Entites/` (namespace `Domain.Entites`, enums dans `Domain/Enums.cs`, namespace `Domain`) :

```
// ===== Collection "utilisateurs" =====
Utilisateur (abstraite) { Id, Pseudo (index unique), Mdp (toujours haché), Nom, Prenom, Role (abstrait) }
Enfant : Utilisateur { Role => Enfant, Solde }   // Solde modifié uniquement par $inc atomique
Parent : Utilisateur { Role => Parent }
// Héritage du diagramme UML conservé côté C#, stocké dans une seule collection avec "role"
// comme discriminant. L'ancienne classe Identifiant est fusionnée dans Utilisateur.

// ===== Collection "taches" =====
Tache {
  Id, Titre, Description, Statut (StatutTache: Disponible|Verrouillee|Desactivee),
  TypeTache (Individuelle|Commune), EnfantId? (uniquement si Individuelle),
  ValeurBase, FrequenceReinitialisation (Quotidienne|Hebdomadaire),
  ExecutionMax, ExecutionFaite (défaut 0),
  Realisations: List<Realisation>,   // sous-documents embarqués
  UpdatedAt?                         // synchronisation mobile
}
Realisation { Id, EnfantId, DateDeclaration, Statut (DeclareeFaite|Validee|Refusee), GainTotal? }
// GainTotal = snapshot figé à la validation (ValeurBase + bonus libre).
// Chaque déclaration (y compris après un refus) ajoute un nouveau sous-document, jamais d'écrasement.

// ===== Collection "recompenses" =====
Recompense {
  Id, Titre, TypeRecompense (Individuelle|Commune),
  PrixMin, PrixMax, TauxAugmentation, TauxDiminution, DelaiInactiviteJours,
  FrequenceReinitialisationStock (Hebdomadaire|Mensuelle|Illimitee), StockMax,
  Stock?, PrixActuel?, Statut? (Disponible|Verrouillee|Desactivee)   // uniquement si Commune
  ParEnfant?: List<EtatRecompenseEnfant>                              // uniquement si Individuelle
  Achats: List<Achat>,               // sous-documents embarqués, pour les deux types
  UpdatedAt?                         // synchronisation mobile
}
EtatRecompenseEnfant { EnfantId, Stock, PrixActuel, Statut }   // un par enfant
Achat { Id, EnfantId, DateAchat, PrixPaye (snapshot figé à l'achat), Statut (EnAttenteDeValidation|Validee|Refusee) }
```

Les fabriques `CreerCommune()`/`CreerIndividuelle()` et les constructeurs privés ont été retirés (commit `06536ba`) : entités en setters publics avec valeurs par défaut, pour simplifier la désérialisation MongoDB.

**Mapping MongoDB** : les noms de champs en base suivent la page 6, *snake_case/camelCase mélangés, assumé* (`type_tache`, `enfant_id`, `prix_actuel`, mais `dateDeclaration`, `gainTotal`, `dateAchat`, `prixPaye`, `parEnfant`, `updatedAt`). Décision (30/09/2026) : mapping via **`BsonClassMap` dans `Infrastructure`**, et non via des attributs `[BsonElement]` sur les entités, pour que `Domain` reste sans dépendance au driver MongoDB. Le même mapping configure le discriminant `role`, les enums stockés en texte et les `Id` (`ObjectId` en base ↔ `string` en C#). **Fait** : `Infrastructure/Mapping/MongoMapping.cs`, appelé en tête de `AddInfrastructure`. Points d'attention : l'`Id` d'un sous-document (`Realisation`, `Achat`) n'est pas généré par le driver et doit être renseigné par le code (`ObjectId.GenerateNewId().ToString()`) ; un `EnfantId` vide fait échouer la sérialisation ; toujours utiliser `DateTime.UtcNow`.

**Opérations atomiques** (détail en page 6) : chaque action conditionnelle est un `findOneAndUpdate` unique ; en cas d'échec, un `findOne` de diagnostic (lecture seule) détermine le code d'erreur. Pas de transaction multi-documents (pas de replica set) : les opérations touchant deux documents (solde + tâche/récompense) sont ordonnées pour que l'étape conditionnelle passe en premier et qu'un échec se corrige par une compensation simple (remboursement). **Compensations en cas de panne de la seconde écriture** (26/10/2026, tests PE-01 à PE-05) : achat → remboursement ; validation d'une réalisation → réalisation remise `DeclareeFaite` ; refus d'un achat → refus annulé (`AnnulerRefusAchat`) ; puis l'exception remonte (500). Limite assumée : une panne pendant la compensation elle-même, ou un arrêt brutal du processus entre les deux écritures, laisse une incohérence à corriger à la main (message explicite dans le journal pour le refus d'achat).

## 4. Contraintes techniques imposées

- Backend API : REST en C# / .NET.
- Base de données distante : NoSQL, MongoDB (imposé).
- Base de données locale mobile : **SQLite (`expo-sqlite`, inclus dans Expo Go)**, décision du 26/10/2026. Ce qui est permis hors ligne :
  - Enfant : voir ses tâches, ses récompenses et son solde (dernière copie, avec la date de mise à jour) ; **déclarer une tâche en différé** (file d'actions dans SQLite, envoyée au retour du réseau, le serveur tranche : 409/422 possibles) ; **achat interdit** (prix et stock dynamiques).
  - Parent : voir les réalisations et achats en attente (dernière copie) ; **valider/refuser interdit hors ligne** (crédite/rembourse des points, le parent doit voir l'état réel).
  - Connexion : la première exige le réseau ; une session déjà ouverte affiche le cache de cet utilisateur (chaque ligne rattachée à son `id`). Token jamais dans SQLite (stockage sécurisé). File d'actions conservée si le token expire (60 min) et envoyée après reconnexion ; **clé d'idempotence** côté back pour qu'une déclaration renvoyée ne compte pas double.
- Application mobile : React Native, avec **Expo** (TypeScript), Android uniquement. Choix du 22/10/2026, d'après la doc de Johann Valle sur Confluence (build Android, lancement du front) : développement avec **Expo Go** (QR code, pas de module natif donc pas de development build ni de SDK Android), APK final construit avec **EAS** (`eas build --platform android`, en ligne sur les serveurs Expo ; build local possible avec JDK 17 + SDK Android). Pas de NativeWind (styles React Native de base).
- Authentification : login (création de compte + connexion), routes sécurisées par token JWT (identité + rôle), comme le prévoit la page 5 - API (`Authorization: Bearer` sur toutes les routes sauf `/auth/login` et `/health` ; `POST /auth/login` et `POST /enfant` y sont spécifiés depuis le 05/10/2026). **Une seule famille** (limite MVP assumée, à documenter en page 11) : un parent « admin » présent en base via le jeu de données initial, qui crée les comptes de ses enfants (`POST /enfant`) — c'est la « création de compte » de l'étape 9. **Commencée le 13/10/2026** (après le topo identification du 12/10) : ticket FR403-773 (« En cours »), branche `FR403-773-authentification`. Réponse du login fixée le 14/10/2026 en page 5 : `{ token, expiresIn, role, id }`, l'identité et le rôle étant lus **uniquement dans le token**, jamais dans l'URL ou le body. Fait : hachage, login + JWT, routes fermées par défaut avec rôles, Swagger Bearer, `POST /enfant` (détail section 6). L'en-tête provisoire `X-Enfant-Id` a disparu.
- Conteneurisation : Docker obligatoire pour le backend + MongoDB (2 services). **Fait** (voir section 6).
- CI/CD : pipeline GitLab, au minimum un stage BUILD ; TESTS et PUBLISH en option. **Commencé le 20/10/2026** (ticket FR403-904, branche `FR403-904-ci-cd-gitlab`) : `.gitlab-ci.yml` avec stages `build` et `test` **verts** sur le runner partagé `salle-101` (executor docker) ; `test` lance les 221 tests (213 d'intégration + 8 unitaires, 26/10/2026) avec un service `mongo:8.0` (alias `mongo`, `MONGODB_URI_TESTS`), précédé d'une attente du port 27017 (60 s max). Stage `publish` **vert** (20/10/2026) : `docker build` + `push` via un service `docker:27-dind` (runner `privileged`, pas de `docker.sock`) vers le registry privé du collègue `10.6.0.9:5000/julien-simon/ptit-budget-api`, tags `$CI_COMMIT_SHORT_SHA` + `latest` . Limites assumées, à noter en page 10 : registry en HTTP sans authentification (`--insecure-registry`, registry GitLab de l'école inutilisable) et TLS désactivé entre le job et dind (`DOCKER_TLS_CERTDIR: ""`, le runner ne partage pas de volume `/certs`). Stage `deploy` **vert** (21/10/2026) : job `alpine:3.20` qui se connecte en SSH en `ptitbudget@10.6.0.15` (clé dédiée sans phrase de passe `~/.ssh/ptitbudget_ci`, empreintes du serveur vérifiées), copie par `scp` les 2 fichiers compose dans `~/ptit-budget`, puis `pull api` + `up -d --wait --wait-timeout 120` avec `API_IMAGE=$IMAGE:$CI_COMMIT_SHORT_SHA` (la variable du shell l'emporte sur `.env.prod`, qui garde `:latest` pour un lancement à la main) ; Mongo n'est pas recréé. Variables GitLab de type **`File`** : `SSH_PRIVATE_KEY` (clé normalisée par le job : `\r` retirés, retour à la ligne final ajouté, empreinte affichée par `ssh-keygen -l`) et `SSH_KNOWN_HOSTS` , **protégées** (22/10/2026 : transmises seulement aux pipelines de `main`, branche par défaut et protégée). `publish` et `deploy` réservés à `main` (`rules: if $CI_COMMIT_BRANCH == $CI_DEFAULT_BRANCH`, 22/10/2026) : les autres branches ne lancent que `build` + `test`, et `latest` désigne toujours la dernière version mergée sur `main`.
- Tests : tests d'intégration sans mock, un par critère d'acceptation, avec vérification de l'état final de la BDD. Infrastructure de tests **en place** (projet `Api.IntegrationTests`, voir section 6) ; tests métier à écrire au fil de l'implémentation des routes US1/US2.
- Qualité de code : règles de style intégrées à l'IDE, sauvegardées dans Git.
- Convention de nommage du code retenue : tout en français (classes, méthodes, propriétés en PascalCase), sauf mots-clés techniques universels.

## 5. Architecture du dépôt

### Backend (.NET)

Clean Architecture, .NET 8, 6 projets référencés par `PtitBudget.sln`, à la racine du dépôt (`Domain`, `Domain.Tests`, `Application`, `Infrastructure`, `Api`, `Api.IntegrationTests`). C'est déjà l'équivalent d'une architecture hexagonale : `Domain` = cœur métier, `Application` = use cases/ports (interfaces de repository à y placer), `Infrastructure` + `Api` = adapters (sortie et entrée).

| Projet | Rôle | État |
| --- | --- | --- |
| `Domain/Entites/` | Entités métier (voir section 3) | **Fait** — restructurées autour des 3 collections |
| `Domain/Enums.cs` | Enums métier | **Fait** |
| `Domain/ServicePrixRecompense.cs` | Logique pure hausse/baisse de prix et règle d'inactivité `EstInactive` (fonctions statiques, sans dépendance) | **Fait** — hausse/baisse testées en TDD (unitaires), `EstInactive` couverte par les tests d'intégration B-02 à B-08 |
| `Domain.Tests/` | Tests xUnit | **Fait** pour `ServicePrixRecompense` (8 tests : nominal/dépassement/frontière pour hausse et baisse + 2 grands montants, calcul en `long`) |
| `Application/` | Cas d'usage / orchestration, interfaces de repository (ports) | Cas d'usage US1/US2 faits (voir section 6) ; ports de l'authentification `IHacheurMotDePasse`, `IGenerateurToken`, `IUtilisateurRepository` ; cas d'usage `Connexion/ServiceConnexion` (login) et `Comptes/ServiceComptes` (création d'un enfant) |
| `Infrastructure/` | Implémentations techniques — connexion MongoDB (`DependencyInjection.cs`, lit `MONGODB_URI`), `MongoDbContext`, repositories | Mapping (`Mapping/MongoMapping.cs`) et `MongoDbContext` alignés sur les 3 collections ; `EnfantRepository` (crédit/débit atomiques `$inc`) `TacheRepository` (lecture des tâches visibles, déclaration, validation, refus, agrégation des réalisations en attente) et `RecompenseRepository` (lecture des récompenses visibles, réservation atomique Commune/Individuelle, agrégation des achats en attente, validation et refus d'un achat avec `arrayFilters`, lecture et baisse conditionnelle pour la routine d'inactivité) ; `Securite/HacheurMotDePasse` (bcrypt via BCrypt.Net-Next, coût 12, singleton), `Securite/GenerateurJwt` + `ReglagesJwt` (HS256, 60 min) ; index unique `pseudo_unique` sur `utilisateurs` (`MongoDbContext.CreerIndexAsync`, appelé au démarrage par `Api/Demarrage/CreationIndexMongo`) |
| `Api/` | Point d'entrée ASP.NET Core (controllers), Swagger, health check `/health` | **Toutes les routes US1 faites** (branche `FR403-89`) ; **Toutes les routes US2 faites** (branche `FR403-94`), routine de baisse de prix comprise (`POST /recompense/baisse-inactivite` + tâche de fond `Api/Routines/RoutineBaissePrix.cs`), corps vides (`return Ok()`) |
| `Api.IntegrationTests/` | Tests d'intégration xUnit sans mock (`WebApplicationFactory` + Mongo de test) | **213 tests verts** (26/10/2026) — infrastructure (`FabriqueApi`, `TestIntegration`, smoke test `/health`) + tests US1 par route + tests de scénario S-01 (US1) et S-02 (US2) + tests US2 de `GET /recompense` (L-01 à L-05) , `acheter` (A-01 à A-11) , `GET /achat/en-attente` (E-01 à E-04), `achat/{id}/valider` (VA-01 à VA-07) , `achat/{id}/refuser` (RA-01 à RA-06) , routine de baisse de prix (B-01 à B-08, `BaissePrixTests.cs`) et panne de la base (P-01, `PanneBaseTests.cs` avec `FabriqueApiSansBase`) + authentification : hachage (H-01 à H-05, `HachageTests.cs`), login (C-01 à C-07, `ConnexionTests.cs`), sécurité de toutes les routes (Z-01 à Z-10, `SecuriteTests.cs`, liste unique des routes protégées), création d'un enfant (N-01 à N-11, `EnfantsTests.cs`), limitation des tentatives de login (T-01 à T-03, `TentativesTests.cs` avec `FabriqueApiLoginLimite`, une API neuve par test) + jeu de données initial de prod (J-01 à J-08, `JeuDeDonneesProdTests.cs`) + **retour de l'encadrant du 26/10/2026** (branche `tests-retour-encadrant`) : grands montants (GM-01 à GM-08, `GrandsMontantsTests.cs`), appels simultanés (SI-01 à SI-08, `SimultanesTests.cs`, `Task.WhenAll` de 10 requêtes), pannes entre deux écritures (PE-01 à PE-05, `PannesEcrituresTests.cs` avec `FabriqueApiAvecPannes` : vrais repositories enveloppés d'un injecteur de panne) + clé d'idempotence de la déclaration (I-01 à I-08, `IdempotenceTests.cs`, branche `idempotence-declaration`) |

### Front mobile (React Native / Expo)

Stack et tooling totalement différents du backend .NET : isolé dans un dossier `front/` à la racine du dépôt (décision du 09/10/2026, remplace le nom `mobile/` ; même dépôt Git, un seul remote), pour ne pas mélanger la `.sln` et le tooling Metro/npm. Le back reste à la racine. Toute config JS/TS (ESLint, Prettier, `package.json`) uniquement dans `front/`.

```
front/
├── src/
│   ├── domain/      # logique métier côté client si besoin (hexagonale légère)
│   ├── ports/        # interfaces vers l'API backend
│   └── adapters/     # appels HTTP, stockage local (SQLite)
```

Projet créé le 22/10/2026 (`create-expo-app`, modèle `blank-typescript`, Expo SDK 58, React Native 0.88 : Expo Go ne fait tourner qu'un seul SDK, celui de sa version, et le Play Store le met à jour tout seul (passé de 57 à 58 le 23/10/2026) → suivre le SDK de l'Expo Go du téléphone, montée de version avec `npx expo install expo@^<SDK>.0.0` puis `npx expo install --fix` et `npx expo-doctor`). L'adresse de l'API est lue dans `front/.env` (`EXPO_PUBLIC_API_URL`, jamais commité ; modèle `front/.env.example`) : prod `http://10.6.0.15:8102`, ou back de dev du PC via son IP (`hostname -I`), jamais `localhost` (c'est le téléphone qui appelle). Le téléphone doit être sur un réseau qui joint cette adresse. Toujours ajouter une bibliothèque avec `npx expo install` (versions compatibles avec le SDK), voir `front/AGENTS.md`.

**Gestion des erreurs d'authentification côté front (décision du 19/10/2026)**, centralisée dans l'adapter HTTP (`front/src/adapters/`), jamais dans les écrans :
- **401** (token absent/invalide/expiré) → effacer le token, renvoyer vers l'écran de connexion ;
- **403** (token valide, mauvais rôle) → rester connecté, message neutre « Action non autorisée », retour à l'accueil du rôle de l'utilisateur (une 403 ne devrait jamais arriver : écrans choisis selon `role` du login ; si elle survient = bug du front ou manipulation, la logger en dev) ;
- autres codes (404, 409, 422…) → laissés à l'écran, qui affiche le message de l'API.

## 6. État actuel du dépôt

- `Domain/Entites/` et `Domain/Enums.cs` : entités restructurées autour des 3 collections, conformes à la page 6 - BDD révisée le 28/09 (voir section 3).
- `ServicePrixRecompense` (hausse/baisse de prix) implémentée en TDD complet, 8 tests xUnit tous verts (dont 2 grands montants, 26/10/2026).
- `Infrastructure` : Mongo branché sur le DI (`IMongoClient` / `IMongoDatabase` en singleton), mapping `MongoMapping` actif, `MongoDbContext` sur les 3 collections (`Utilisateurs`, `Taches`, `Recompenses`, plus la vue filtrée `Enfants` = `Utilisateurs.OfType<Enfant>()`), `EnfantRepository` (lecture, création, débit conditionnel atomique, crédit) fonctionnel sur `utilisateurs`.
- `Application` : ports `IEnfantRepository`, `ITacheRepository`, `IRecompenseRepository` ; cas d'usage `Recompenses/ServiceRecompenses` (côté enfant : choisit l'état propre à l'enfant, racine pour une Commune ou entrée `parEnfant` pour une Individuelle, vue `RecompenseVisible` ; achat en 4 étapes de la page 6 : lecture du prix, débit conditionnel, réservation atomique, remboursement + diagnostic si échec ; résultat `ResultatAchat` + enum `ErreurAchat`) et `Recompenses/ServiceAchats` (côté parent, vue de lecture `AchatEnAttente` ; validation : lecture de l'achat, hausse via `ServicePrixRecompense.HaussePrix` du Domain, mise à jour atomique, résultat `ResultatValidationAchat` + enum `ErreurAchatParent` ; refus : récompense d'abord puis remboursement du prix payé via `CrediterSolde`, résultat `ResultatRefusAchat`) ; cas d'usage `Taches/ServiceTaches` (côté enfant) et `Taches/ServiceRealisations` (côté parent) — le controller n'appelle que des services, jamais un repository ; résultats métier `ResultatDeclaration`, `ResultatValidation`, `ResultatRefus` (+ enums `ErreurDeclaration`, `ErreurRealisation`) traduits en HTTP par l'Api ; vue de lecture `RealisationEnAttente`.
- `Api` : controllers `Taches`, `Realisations`, `Recompenses`, `Achats` avec les routes des 2 US. **US1 complète, implémentée en TDD** : `GET /tache` (FR403-786, G-01 à G-05), `POST /tache/{id}/declarer` (FR403-112, D-01 à D-09), `GET /realisation/en-attente` (FR403-816, R-01 à R-04 : agrégation `$unwind`/`$lookup`, enfant `{ id, prenom }`, plus anciennes en premier), `POST /realisation/{id}/valider` avec bonus (FR403-114/118, V-01 à V-08 : tâche d'abord, crédit ensuite), `POST /realisation/{id}/refuser` (FR403-831, F-01 à F-07) ; test de scénario S-01 (`ScenariosTests.cs`) enchaînant tout le parcours. **US2 complète, implémentée en TDD** (branche `FR403-94`) : `GET /recompense` (FR403-833, L-01 à L-05 : Communes + Individuelles ayant une entrée pour l'enfant, prix/stock/statut propres à l'enfant, historique des achats exclu ; `statut` ajouté au contrat de la page 5 le 08/10/2026 pour le grisage, comme `GET /tache`)  ; `POST /recompense/{id}/acheter` (FR403-98, couvre aussi FR403-102 et FR403-108 ; A-01 à A-11 : débit conditionnel `TenterDebiterSolde` qui renvoie le nouveau solde, réservation atomique stock - 1 + verrou + achat au prix figé, Individuelle via `parEnfant.$`, remboursement avant diagnostic ; 409 distinct pour une Individuelle déjà en attente) ; `GET /achat/en-attente` (FR403-834, E-01 à E-04 : même agrégation que les réalisations sur le tableau `achats`, `enfant: { id, prenom }` réutilise `EnfantResumeDto`, plus anciens en premier — précisé en page 5 le 08/10/2026) ; `POST /achat/{id}/valider` (FR403-99 + FR403-100 prix plafond, VA-01 à VA-07 : achat `Validee`, prix augmenté plafonné à `prix_max`, déverrouillage, solde et stock inchangés ; Individuelle : `parEnfant.$[e]` via `arrayFilters` car `$` est déjà pris par `achats`) ; `POST /achat/{id}/refuser` (FR403-837, RA-01 à RA-06 : achat `Refusee`, stock + 1, déverrouillage, prix inchangé, puis remboursement du **prix payé** ; Individuelle via `parEnfant.$[e]`). Routine de baisse de prix par inactivité (FR403-135 + FR403-105 prix plancher, B-01 à B-08) : cas d'usage `ServiceBaissePrix` (règles `EstInactive` et `BaissePrix` du Domain, écriture conditionnelle « encore Disponible et prix encore celui lu »), route `POST /recompense/baisse-inactivite` (rôle Parent) et `BackgroundService` quotidien non enregistré en `Testing`. Test de scénario S-02 (`ScenariosTests.cs`) enchaînant tout le parcours US2 (achat, verrou pour l'autre enfant, validation avec hausse, rachat au nouveau prix, refus avec remboursement). Identité de l'appelant lue à un seul endroit (`Api/Identite/Appelant.cs`, claim `sub` du token) ; validation des identifiants à un seul endroit (`Api/Validation/Identifiant.cs`, 400 ProblemDetails avant tout accès à la base) ; DTO de réponse dans `Api/Dtos/` (exactement les champs de la page 5) ; enums renvoyés en texte (`JsonStringEnumConverter` dans `Program.cs`). `Program.cs` enregistre l'Infrastructure, les services et expose `/health` (utilisé par le healthcheck Docker).
- Dockerisation complète et fonctionnelle : `Dockerfile` (build multi-stage pour test/prod) + `Dockerfile.dev` (SDK + `dotnet watch`), `docker-compose.yml` (base commune) + overrides `dev`/`test`/`prod`, `Makefile` de raccourcis.
- `Api.IntegrationTests` (branche `FR403-758-tests-integration`) : `FabriqueApi` (`WebApplicationFactory<Program>`, environnement `Testing`, remplace `MONGODB_URI` par la base de test `localhost:27018`, surchargeable via `MONGODB_URI_TESTS` pour la CI) ; classe de base abstraite `TestIntegration` (`IClassFixture<FabriqueApi>` + `IAsyncLifetime` : expose `Client` et `Contexte`, vide les 3 collections par `DeleteMany` avant chaque test — index conservés) ; parallélisme xUnit désactivé (base partagée) ; `SanteTests` (smoke test `/health`, vérifie aussi la connexion Mongo via le nettoyage) ; `FabriqueApiSansBase` (dérive de `FabriqueApi`, base injoignable sur le port 1 avec un délai de 0,5 s) pour `PanneBaseTests` (P-01 : 500 `ProblemDetails` sans détail technique ; n'hérite pas de `TestIntegration`, dont le nettoyage a besoin de la base). Piste pour l'étape 8 : faire vérifier MongoDB par `/health` (aujourd'hui « Healthy » même base tombée). Stratégie actée : un test indépendant par critère d'acceptation (Arrange en base, pas de tests chaînés) + un test de scénario par US enchaînant tout le parcours dans une seule méthode, une fois les routes implémentées.
- Choix d'implémentation US1 : opérations atomiques `findOneAndUpdate` conditionnelles + diagnostic `findOne` en cas d'échec ; verrouillage/déverrouillage à la limite en seconde étape conditionnelle (« option A », le compteur `$expr` protège la limite) ; filtres `$elemMatch` + opérateur positionnel `$` pour cibler une réalisation ; agrégation écrite en `BsonDocument` (formes intermédiaires), protégée par les tests.
- Pipeline GitLab CI : `.gitlab-ci.yml`, stages `build` + `test` + `publish` + `deploy` verts (voir section 4).
- Prod déployée (21/10/2026) sur **http://10.6.0.15:8102** : dossier `/home/ptitbudget/ptit-budget` (droits 700 : `.env.prod` en 600 aux secrets générés par `openssl rand`, + les 2 fichiers compose), utilisateur dédié `ptitbudget` (groupe `docker`, connexion par clé uniquement), projet Compose `ptit_budget-prod` ; `docker-compose.prod.yml` utilise `image: ${API_IMAGE}` (plus de build sur le serveur).
- Jeu de données initial de prod (FR403-985, 22/10/2026) : `Infrastructure/Seed/JeuDeDonneesProd.cs`, appelé dans `Program.cs` uniquement en `Production` et seulement si `utilisateurs` est vide. Famille de démonstration : parent `julien`, enfants `arya` et `hanae` (solde 20), 11 tâches et 8 récompenses, toutes `Disponible`, sans réalisation ni achat en attente. Mots de passe `MDP_PROD_JULIEN/ARYA/HANAE` lus dans `.env.prod` du serveur (transmis par `docker-compose.prod.yml`), tous vérifiés avant la moindre insertion : s'il en manque un, l'API ne démarre pas. Utilisateurs insérés en premier (signal « déjà initialisée ») ; interruption en cours d'insertion → vider la base de prod et redémarrer. Exécuté au déploiement du 22/10/2026, login `julien` vérifié en prod.
- Front mobile (branche `front-mobile`, poussée, à renommer avec la clé du ticket Jira pas encore créé) : **mergé dans `develop` et `main` le 26/10/2026**. Écrans : connexion, enfant « Mes tâches » (bouton « Fait ! » + confirmation), parent « Tâches à valider » (lecture seule). BDD locale SQLite (3 tables : copie des tâches, copie des réalisations en attente, file `actions_en_attente`), repli hors ligne et file de déclarations avec `Idempotency-Key` (détail page Confluence 9). Tester après une modif : fermer Expo Go + `npx expo start -c` (`r` ne suffit pas toujours). **APK** : `eas.json` profil `apk` (`EXPO_PUBLIC_API_URL` = prod `http://10.6.0.15:8102`), projet EAS `@julien_simon/ptit-budget`, clé de signature gérée par Expo ; build `npx eas-cli build --platform android --profile apk --non-interactive --no-wait` (le `!` de Claude Code n'est pas interactif), APK du 26/10/2026 testé sur téléphone (connexion + déclaration en prod). Reste : écrans récompenses/solde, valider/refuser côté parent, session persistante (`expo-secure-store`, aujourd'hui token en mémoire : hors ligne seulement tant que l'app reste ouverte).
- Authentification (FR403-773, branche `FR403-773-authentification`) en cours, en TDD. **Fait** :
  - hachage (commit `9c98936`) : port `IHacheurMotDePasse` (`Hacher`, `Verifier(hash, motDePasse)`, faux sans exception sur une empreinte illisible), adapter bcrypt coût 12 (attention, la bibliothèque prend `Verify(motDePasse, hash)`) ;
  - login (commit `ca60bd5`) : `POST /auth/login` → `{ token, expiresIn, role, id }`, JWT HS256 de 60 min (claims `sub`, `role`, `iss`, `aud`, `exp`), clé `JWT_CLE` ≥ 32 octets lue dans `.env` (l'API refuse de démarrer sinon) + `JWT_EMETTEUR` / `JWT_AUDIENCE` ; même 401 « Pseudo ou mot de passe incorrect » pour pseudo inconnu ou mauvais mot de passe, empreinte factice contre l'attaque temporelle, pseudo normalisé (`Utilisateur.NormaliserPseudo`) ;
  - routes protégées (commit `a5fc2e6`) : `FallbackPolicy` (fermé par défaut), `[Authorize(Roles = …)]`, `[AllowAnonymous]` sur le login, `/health` ouvert, `UseStatusCodePages` (401/403 en ProblemDetails), `MapInboundClaims = false`, `ClockSkew = 0` ; tests via `JetonsDeTest`, `ClientEnfant(id)` / `ClientParent` / `ClientAvecToken` ;
  - Swagger Bearer + mots de passe du jeu de dev depuis `.env.dev` (`MDP_DEV_JULIEN/ARYA/HANAE`, hachés au démarrage, seulement si `Mdp` vide) (commit `c29f8c8`) ;
  - `POST /enfant` (rôle Parent) : DTO sans `role` ni `solde` (assignation de masse), pseudo normalisé puis `^[a-z0-9_-]{3,20}$`, mot de passe 8 caractères minimum et 72 **octets** maximum (bcrypt), insertion directe et index unique → 409 « Ce pseudo est déjà utilisé » (pas de recherche préalable : condition de course, N-06), réponse 201 `{ id, pseudo, nom, prenom, solde }` (commit `f2830b7`) ;
  - limitation des tentatives de login : limiteur intégré .NET (`AddRateLimiter`, politique `"login"` + `[EnableRateLimiting]` sur le login seul), par IP, fenêtre fixe d'une minute, seuil `LOGIN_ESSAIS_PAR_MINUTE` (5 par défaut, 100 000 dans `FabriqueApi`), 429 ProblemDetails « Trop de tentatives, réessayez dans une minute » + `Retry-After`, bloqué avant la vérification du mot de passe ; compteur en mémoire (une seule instance, remis à zéro au redémarrage).
  Vérification manuelle dans Swagger faite le 19/10/2026 (login, routes protégées, 401/403) ; pages Confluence 5 (règles pseudo/mot de passe, 429, encadré provisoire retiré) et 8 (tests H/C/Z/N/T) à jour.
  Page Confluence 11 - Login rédigée le 19/10/2026 (token, 2 diagrammes de séquence PlantUML, protection des routes + matrice des droits, limites assumées dont HTTPS).
  **Reste** : compléter le cours débutant en Claude Docs (voir mémoire), puis merge `develop` + `main` et ticket FR403-773 à « Terminé ».
- Backlog Jira (projet FR403) peuplé pour US1 et US2, avec sous-tâches "Création Class X" closes au fur et à mesure de l'avancement ci-dessus.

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
4. Prod (image publiée par la CI, choisie par `API_IMAGE` dans `.env.prod`, volume Mongo persistant) :
   ```bash
   make up-prod
   make down-prod   # ne jamais ajouter -v : supprimerait le volume mongo_prod
   make logs-prod
   ```

### Front mobile (dans `front/`)

```bash
cd front
cp .env.example .env     # puis choisir l'adresse de l'API
npm install
npx expo start           # QR code à scanner avec Expo Go sur le téléphone
npx tsc --noEmit         # vérification des types
```

### Tests

```bash
dotnet test                                  # tous les tests
dotnet test Domain.Tests/Domain.Tests.csproj # uniquement Domain.Tests
make mongo-test && dotnet test Api.IntegrationTests  # tests d'intégration (Mongo de test seul, port 27018)
dotnet watch test                            # relance automatique à chaque sauvegarde
```

### Une fois l'API lancée

- Swagger (dev uniquement) : `/swagger`
- Health check : `/health`
- Requêtes d'exemple prêtes à l'emploi : `Api/back.http`

## 8. Conventions

- Réponses, commentaires de code et messages de commit en français, sauf éléments techniques universellement anglais (noms de variables, statuts d'API type `PENDING`/`VALIDATED`, mots-clés de langage).
- Style de code C# : voir `.editorconfig` (indentation 4 espaces, interfaces préfixées `I`, encodage utf-8-bom, fins de ligne LF). Propriétés/méthodes en PascalCase.
- **Une branche par US** (convention confirmée avec les formateurs, remplace l'ancienne convention "une branche par tâche") : `FR403-89-us1-validation-tache`, `FR403-94-us2-delivrance-recompense`. Un ticket Jira de type Tâche transverse a aussi sa propre branche (ex. `FR403-666-repository-mongodb`). Les sous-tâches Jira ne sont jamais des branches : elles sont référencées individuellement dans les messages de commit (`FR403-X: ...`).
- Branches de base : `develop` et `main` — seule `main` est présentée en soutenance.
- Dépôt distant : `ssh://git@git.uha4point0.fr:22222/UHA40/fil-rouge-2026/4.0.3/ptit-budget.git`

## 9. Points ouverts (ne pas trancher silencieusement)

- **Authentification, clés JWT des serveurs** : `.env.test` et `.env.prod` n'existent pas encore en local (seuls les `.example`, qui contiennent déjà les `JWT_*`) ; à créer sur les serveurs avec une clé différente par environnement (ex. `openssl rand -base64 48`), en même temps que la CI.
- **Limites acceptées de la validation d'un achat (08/10/2026)** : (1) le prix est lu puis écrit en deux temps — sans risque aujourd'hui (la récompense ou l'entrée de l'enfant est verrouillée par l'achat), et la routine de baisse de prix ignore les récompenses verrouillées (fait le 08/10/2026) ; (2) le déverrouillage remet `Disponible`, donc une récompense passée `Desactivee` à la main en base pendant l'attente serait réactivée (impossible via l'API dans le MVP).
- **Réinitialisation de la limite d'une tâche par le parent (FR403-119)** : mise de côté (décision du 08/10/2026) — aucune route prévue en page 5 ; à trancher plus tard (route manuelle, routine périodique selon `frequence_reinitialisation`, ou hors MVP).
- BDD locale mobile : **tranché le 26/10/2026 → SQLite** (voir section 4). Reste à concevoir : forme de la clé d'idempotence côté back (en-tête ou champ du body, stockage côté `realisations`).
- **HTTP en clair dans l'APK** : **fait le 26/10/2026** (`expo-build-properties`, `usesCleartextTraffic: true` dans `app.json`), à retirer quand l'API sera en HTTPS.
- **HTTPS en production** : l'API ne gère pas le TLS elle-même ; prévu derrière un reverse proxy (Nginx/Traefik) avec certificat, à mettre en place avec le déploiement (limite notée en page 11).
- **Pipeline GitLab CI** : `publish`/`deploy` avec les variables protégées vérifiés sur `main` (merges FR403-904 et FR403-985, 22/10/2026). Serveur de prod partagé avec le projet `vsm` du collègue : ne jamais toucher aux conteneurs `vsm-*` ni lancer de `prune`.
- **MongoDB 8 et noyaux Linux 6.19 à 7.0.13 (SERVER-121912, constaté le 20/10/2026)** : sur ces noyaux, `mongod` refuse de démarrer (log `"s":"F"`, « Linux kernel versions 6.19 and newer has a known incompatibility ») ; le serveur Salle-101 est concerné, pas le poste local (6.17). Cause : l'image `mongo:8.0` met `GLIBC_TUNABLES=glibc.pthread.rseq=0`, ce qui laisse rseq à TCMalloc (cassé sur ces noyaux). Contournement : `GLIBC_TUNABLES=glibc.pthread.rseq=1` (rseq rendu à la glibc). **Fait** dans `.gitlab-ci.yml` (variable du service seul) et dans `docker-compose.yml` (service mongo, commun aux 3 environnements, 21/10/2026) : le serveur de prod `10.6.0.15` est en noyau 7.0.0, donc concerné. À retirer partout quand les serveurs auront un noyau ≥ 7.0.14. Piste écartée : passer en `mongo:7.0` (version différente de la prod).
- Valeurs chiffrées du modèle économique (montants de base des tâches, taux_augmentation / taux_diminution, delai_inactivite_jours, stock_max) — non encore définies, config prévue directement en base pour cette version (pas d'admin CRUD).
- `UseHttpsRedirection` émet un warning en tests (`Failed to determine the https port`) — sans effet, laissé tel quel.
- Repository `recompenses` à compléter au fil des routes US2. Interfaces (ports) côté `Application`, implémentations (adapters) côté `Infrastructure`.
- Points ouverts de la page 6 : index (unique sur `utilisateurs.pseudo` **fait** le 14/10/2026 ; `taches.realisations.statut` à décider), passage automatique en `Verrouillee` quand le compteur atteint la limite (même opération via un update avec pipeline, ou seconde étape conditionnelle) — à trancher en codant `declarer`.

## 10. Documentation

La documentation officielle du projet (cahier des charges, UML, etc.) vit sur Confluence, avec une nomenclature de pages stricte. Ce fichier ne s'y substitue pas ; il sert de mémo technique pour travailler dans ce dépôt.
