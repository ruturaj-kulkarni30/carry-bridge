#!/usr/bin/env bash
set -euo pipefail
: "${SQL_ADMIN_ID:?Set SQL_ADMIN_ID}" "${SQL_ADMIN_LOGIN:?Set SQL_ADMIN_LOGIN}"
[[ "$SQL_ADMIN_ID" =~ ^[0-9a-fA-F-]{36}$ ]] || exit 2
args=(--resource-group rg-carrybridge-dev --template-file infra/dev.bicep --parameters "sqlAdminId=$SQL_ADMIN_ID" "sqlAdminLogin=$SQL_ADMIN_LOGIN" --mode Incremental)
az deployment group what-if "${args[@]}" --result-format ResourceIdOnly
case "${1:-preview}" in
  preview) exit 0 ;;
  apply) [[ "${2:-}" == CREATE-DEV ]] || { echo "Confirmation required"; exit 2; } ;;
  *) exit 2 ;;
esac
az deployment group create "${args[@]}" --query properties.outputs -o json
