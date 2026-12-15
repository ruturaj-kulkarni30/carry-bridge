#!/usr/bin/env bash
set -euo pipefail
: "${SQL_ADMIN_ID:?Set SQL_ADMIN_ID}" "${SQL_ADMIN_LOGIN:?Set SQL_ADMIN_LOGIN}"
[[ "$SQL_ADMIN_ID" =~ ^[0-9a-fA-F-]{36}$ ]] || exit 2
work=$(mktemp -d)
trap 'rm -f "$work/dev.bicep" "$work/dev.json" "$work/outputs.json"; rmdir "$work"' EXIT
# Pin the complete reviewed template, including plan, SQL offer and all resource types.
tr -d '\r' < infra/dev.bicep > "$work/dev.bicep"
[[ "$(sha256sum "$work/dev.bicep" | cut -d' ' -f1)" == 514e8afb9ce9eb2ee522f55bb3c512e39b4e8c4d2e7d81b9c1304baa3faee993 ]] || {
  echo 'Template changed. Stop for free-tier review; do not blindly update the checksum.' >&2
  exit 1
}
az bicep build --file "$work/dev.bicep" --outfile "$work/dev.json"
jq -e '
  (.resources | length == 4) and
  ([.resources[].type] | sort == (["Microsoft.Web/serverfarms","Microsoft.Web/sites","Microsoft.Sql/servers","Microsoft.Sql/servers/databases"] | sort)) and
  any(.resources[]; .type=="Microsoft.Web/serverfarms" and .sku.name=="F1" and .sku.tier=="Free") and
  any(.resources[]; .type=="Microsoft.Sql/servers/databases" and .sku.name=="GP_S_Gen5" and
    .properties.useFreeLimit==true and .properties.freeLimitExhaustionBehavior=="AutoPause" and
    .properties.maxSizeBytes==34359738368 and .properties.requestedBackupStorageRedundancy=="Local")
' "$work/dev.json" >/dev/null || { echo "Free tier verification failed"; exit 1; }
echo 'Checked: Linux F1, SQL free limit + AutoPause, 32 GiB, local backups. No paid fallback.'
rg=rg-carrybridge-dev
args=(--resource-group "$rg" --template-file "$work/dev.json" --parameters "sqlAdminId=$SQL_ADMIN_ID" "sqlAdminLogin=$SQL_ADMIN_LOGIN" --mode Incremental)
az deployment group validate "${args[@]}" --output none
az deployment group what-if "${args[@]}" --result-format ResourceIdOnly
case "${1:-preview}" in
  preview) exit 0 ;;
  apply) [[ "${2:-}" == CREATE-DEV ]] || { echo "Confirmation required"; exit 2; } ;;
  *) exit 2 ;;
esac
az deployment group create "${args[@]}" --query properties.outputs -o json > "$work/outputs.json"
trap 'echo "Azure verification failed. Check resources and billing now; nothing was rolled back." >&2' ERR
server=$(jq -er '.sqlHost.value | split(".")[0]' "$work/outputs.json")
az appservice plan show -g "$rg" -n asp-carrybridge-dev -o json | jq -e '.sku.name=="F1" and .sku.tier=="Free"' >/dev/null
groupId=$(az group show -n "$rg" --query id -o tsv)
az rest --method get --url "https://management.azure.com$groupId/providers/Microsoft.Sql/servers/$server/databases/CarryBridgeDev?api-version=2023-08-01" |
  jq -e '.properties.useFreeLimit==true and .properties.freeLimitExhaustionBehavior=="AutoPause" and .properties.maxSizeBytes<=34359738368 and .properties.requestedBackupStorageRedundancy=="Local"' >/dev/null
echo 'Azure reports F1 and SQL free tier with AutoPause.'
cat "$work/outputs.json"
