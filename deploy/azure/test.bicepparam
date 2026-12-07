// Parameter des Testsystems. Die Werte für die SQL-Administration kommen aus den
// Variablen des GitHub-Repositorys (siehe docs/BETRIEB.md), nicht aus dieser Datei.
using 'main.bicep'

param umgebung = 'test'
param stufe = int(readEnvironmentVariable('SWR_KOSTENSTUFE', '1'))
param sqlAdminName = readEnvironmentVariable('SWR_SQL_ADMIN_NAME', '')
param sqlAdminObjektId = readEnvironmentVariable('SWR_SQL_ADMIN_OBJEKT_ID', '')
param budgetEmpfaenger = empty(readEnvironmentVariable('SWR_BUDGET_EMAIL', ''))
  ? []
  : [readEnvironmentVariable('SWR_BUDGET_EMAIL', '')]
