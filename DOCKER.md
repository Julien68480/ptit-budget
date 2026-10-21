# Docker — lancement / arrêt par environnement

Base de la future page Confluence "7 - Docker" (lancement/arrêt, explication
docker-compose et Dockerfile).

## Avant de lancer

Copie chaque `.env.<env>.example` vers un `.env.<env>` réel (jamais commité —
seuls les `.example` sont versionnés) et mets de vrais mots de passe dans les
`.env.test` / `.env.prod`.

## Dev (code monté en direct, rechargement automatique)

```bash
docker compose --env-file .env.dev -f docker-compose.yml -f docker-compose.dev.yml up --build
```

Arrêt (en gardant les données) :
```bash
docker compose -f docker-compose.yml -f docker-compose.dev.yml down
```

## Test (base vierge à chaque lancement)

```bash
docker compose --env-file .env.test -f docker-compose.yml -f docker-compose.test.yml up --build
```

Arrêt : `down` suffit, le `tmpfs` fait disparaître les données automatiquement.

## Prod

L'API n'est pas construite sur place : son image est publiée par la CI (stage `publish`)
et téléchargée depuis le registry, choisie par `API_IMAGE` dans `.env.prod`.

```bash
docker compose --env-file .env.prod -f docker-compose.yml -f docker-compose.prod.yml pull api
docker compose --env-file .env.prod -f docker-compose.yml -f docker-compose.prod.yml up -d
```

Arrêt (⚠️ ne JAMAIS ajouter `-v` en prod : ça supprimerait le volume `mongo_prod`) :
```bash
docker compose -f docker-compose.yml -f docker-compose.prod.yml down
```

## Pourquoi deux Dockerfile ?

- `Dockerfile.dev` : image SDK complète + `dotnet watch`, utilisée uniquement
  en dev avec le code monté en bind mount (volume `.:/src`) pour voir les
  modifications sans reconstruire l'image.
- `Dockerfile` : build multi-stage (SDK pour compiler, puis image runtime
  seule, plus légère) utilisé en test et par la CI pour l'image de prod —
  pas de rechargement à chaud, c'est un build figé comme celui qui tournera
  réellement.
