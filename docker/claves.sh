#!/bin/bash
# Inventa las dos contraseñas la primera vez, y después respeta las que ya existen. Cada una va en su propio volumen,
# para que la API solo pueda leer la suya. No salen de Docker ni se escriben en el proyecto.
set -euo pipefail

for quien in administrador aplicacion; do
  archivo="/claves/$quien/clave"

  if [ ! -s "$archivo" ]; then
    # «Aa1-» cumple las reglas de SQL Server; lo secreto es lo demás, 24 bytes al azar.
    printf 'Aa1-%s' "$(head -c 24 /dev/urandom | base64 | tr -d '/+=')" > "$archivo"
  fi

  chmod 444 "$archivo"
done
