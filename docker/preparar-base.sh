#!/bin/bash
# Corre los mismos scripts que se usan a mano. Se pueden repetir: no tocan los datos que ya haya.
set -euo pipefail

# sqlcmd toma las dos del entorno, así que no aparecen en la lista de procesos.
SQLCMDPASSWORD=$(cat /claves/administrador/clave)
ClaveAplicacion=$(cat /claves/aplicacion/clave)
export SQLCMDPASSWORD ClaveAplicacion

for guion in 01-esquema-y-datos 02-usuario-aplicacion; do
  /opt/mssql-tools18/bin/sqlcmd -S base -U sa -C -b -r 1 -i "/base-de-datos/$guion.sql" > /dev/null
  echo "$guion: listo"
done
