#!/usr/bin/env bash
# One-time: lets the daily error digest (GitHub Actions, .github/workflows/error-digest.yml) READ the app's logs.
# Run it in Cloud Shell after deploy/setup-gcp.sh:
#
#   cd ~/flight-radar-pl && git pull && bash deploy/setup-logs.sh
#
# It makes a service account that may only read logs (roles/logging.viewer) and lets GitHub Actions of this
# repository (main branch – the same trust as deploying) act as it. No key file anywhere. Safe to run again.
set -euo pipefail

REPO="PawelOsinskii/flight-radar-pl"
PROJECT="$(gcloud config get-value project 2>/dev/null)"
[ -n "$PROJECT" ] || { echo "Set the project first: gcloud config set project YOUR-PROJECT-ID"; exit 1; }
NUMBER="$(gcloud projects describe "$PROJECT" --format='value(projectNumber)')"
LOGS_SA="flight-radar-logs@$PROJECT.iam.gserviceaccount.com"

gcloud services enable logging.googleapis.com clouderrorreporting.googleapis.com --quiet
gcloud iam service-accounts describe "$LOGS_SA" >/dev/null 2>&1 \
  || gcloud iam service-accounts create flight-radar-logs --display-name "Flight Radar – reads logs for the daily digest"
gcloud projects add-iam-policy-binding "$PROJECT" --member "serviceAccount:$LOGS_SA" --role roles/logging.viewer --condition None --quiet >/dev/null
gcloud iam service-accounts add-iam-policy-binding "$LOGS_SA" --role roles/iam.workloadIdentityUser --quiet \
  --member "principalSet://iam.googleapis.com/projects/$NUMBER/locations/global/workloadIdentityPools/github/attribute.repository/$REPO" >/dev/null
echo "Done: $LOGS_SA may read logs (nothing else)."
