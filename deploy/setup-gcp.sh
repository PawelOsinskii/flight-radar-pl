#!/usr/bin/env bash
# One-time setup of Google Cloud for Flight Radar – run it in Cloud Shell (https://shell.cloud.google.com):
#
#   gcloud config set project YOUR-PROJECT-ID
#   git clone https://github.com/PawelOsinskii/flight-radar-pl.git && cd flight-radar-pl
#   bash deploy/setup-gcp.sh
#
# It makes:
#   - an Artifact Registry repository for the images (only the 3 newest kept – the free 0.5 GB is enough),
#   - two secrets in Secret Manager: the Neon database address and the Travelpayouts token (typed in, never printed),
#   - a service account the app runs as (it may read only those two secrets),
#   - a service account GitHub Actions deploys as, trusted only for pushes to main of this repository
#     (Workload Identity Federation – no key file anywhere).
# Running it again is safe: what exists is kept; secrets get a new version only if you type a value.
set -euo pipefail

REPO="PawelOsinskii/flight-radar-pl"
REGION="europe-west1"          # Cloud Run maps own domains (flytomatch.com) in this region
SERVICE="flight-radar"
PROJECT="$(gcloud config get-value project 2>/dev/null)"
[ -n "$PROJECT" ] || { echo "Set the project first: gcloud config set project YOUR-PROJECT-ID"; exit 1; }
NUMBER="$(gcloud projects describe "$PROJECT" --format='value(projectNumber)')"
RUN_SA="$SERVICE-run@$PROJECT.iam.gserviceaccount.com"
DEPLOY_SA="$SERVICE-deploy@$PROJECT.iam.gserviceaccount.com"
echo "Project: $PROJECT ($NUMBER), region $REGION"

gcloud services enable run.googleapis.com artifactregistry.googleapis.com secretmanager.googleapis.com \
  iamcredentials.googleapis.com sts.googleapis.com --quiet

# images
if ! gcloud artifacts repositories describe "$SERVICE" --location "$REGION" >/dev/null 2>&1; then
  gcloud artifacts repositories create "$SERVICE" --repository-format docker --location "$REGION" --description "Flight Radar images"
fi
cat > /tmp/fr-cleanup.json <<'JSON'
[
  {"name": "keep-3-newest", "action": {"type": "Keep"}, "mostRecentVersions": {"keepCount": 3}},
  {"name": "delete-older", "action": {"type": "Delete"}, "condition": {"olderThan": "1d"}}
]
JSON
gcloud artifacts repositories set-cleanup-policies "$SERVICE" --location "$REGION" --policy /tmp/fr-cleanup.json --no-dry-run --quiet >/dev/null

# service accounts
for sa in "$SERVICE-run:Flight Radar (runs the app)" "$SERVICE-deploy:Flight Radar (GitHub deploys)"; do
  name="${sa%%:*}"; title="${sa#*:}"
  gcloud iam service-accounts describe "$name@$PROJECT.iam.gserviceaccount.com" >/dev/null 2>&1 \
    || gcloud iam service-accounts create "$name" --display-name "$title"
done

# secrets – typed in here, not shown, not saved anywhere else
secret() {
  local name="$1" prompt="$2" value
  gcloud secrets describe "$name" >/dev/null 2>&1 || gcloud secrets create "$name" --replication-policy automatic >/dev/null
  read -rsp "$prompt (Enter = keep the current value): " value; echo
  if [ -n "$value" ]; then printf '%s' "$value" | gcloud secrets versions add "$name" --data-file=- >/dev/null; echo "  saved"; fi
  gcloud secrets add-iam-policy-binding "$name" --member "serviceAccount:$RUN_SA" --role roles/secretmanager.secretAccessor --quiet >/dev/null
}
secret flight-radar-db "Neon address (postgresql://…?sslmode=require)"
secret travelpayouts-token "Travelpayouts API token"

# who may deploy: the deploy account – Cloud Run, pushing images, running the app as the run account
gcloud projects add-iam-policy-binding "$PROJECT" --member "serviceAccount:$DEPLOY_SA" --role roles/run.admin --condition None --quiet >/dev/null
gcloud artifacts repositories add-iam-policy-binding "$SERVICE" --location "$REGION" \
  --member "serviceAccount:$DEPLOY_SA" --role roles/artifactregistry.writer --quiet >/dev/null
gcloud iam service-accounts add-iam-policy-binding "$RUN_SA" --member "serviceAccount:$DEPLOY_SA" --role roles/iam.serviceAccountUser --quiet >/dev/null

# GitHub Actions of this repository (main branch only) may act as the deploy account
gcloud iam workload-identity-pools describe github --location global >/dev/null 2>&1 \
  || gcloud iam workload-identity-pools create github --location global --display-name "GitHub Actions"
if ! gcloud iam workload-identity-pools providers describe "$SERVICE" --location global --workload-identity-pool github >/dev/null 2>&1; then
  gcloud iam workload-identity-pools providers create-oidc "$SERVICE" --location global --workload-identity-pool github \
    --display-name "flight-radar-pl (main)" --issuer-uri "https://token.actions.githubusercontent.com" \
    --attribute-mapping "google.subject=assertion.sub,attribute.repository=assertion.repository,attribute.ref=assertion.ref" \
    --attribute-condition "assertion.repository=='$REPO' && assertion.ref=='refs/heads/main'"
fi
gcloud iam service-accounts add-iam-policy-binding "$DEPLOY_SA" --role roles/iam.workloadIdentityUser --quiet \
  --member "principalSet://iam.googleapis.com/projects/$NUMBER/locations/global/workloadIdentityPools/github/attribute.repository/$REPO" >/dev/null

echo
echo "Done. Send these three lines back (they are not secret):"
echo "GCP_PROJECT=$PROJECT"
echo "GCP_WIF_PROVIDER=projects/$NUMBER/locations/global/workloadIdentityPools/github/providers/$SERVICE"
echo "GCP_DEPLOY_SA=$DEPLOY_SA"
