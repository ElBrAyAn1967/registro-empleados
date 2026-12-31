# Se usan dos imágenes: «api», con la API y la pantalla, y «preparacion», con los scripts de la base.

FROM node:24-slim AS pantalla
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --ignore-scripts --no-audit --no-fund
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilacion
WORKDIR /codigo
COPY .editorconfig global.json Directory.Build.props Directory.Packages.props ./
COPY src/ src/
RUN dotnet publish src/RegistroEmpleados.Api -c Release -o /programa
COPY --from=pantalla /web/dist /programa/wwwroot

# Solo lo necesario para ejecutar: ni compiladores ni código fuente.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /programa
COPY --from=compilacion /programa ./
USER $APP_UID
ENTRYPOINT ["dotnet", "RegistroEmpleados.Api.dll"]

FROM mcr.microsoft.com/mssql/server:2022-CU28-GDR1-ubuntu-22.04 AS preparacion
COPY base-de-datos/*.sql /base-de-datos/
COPY docker/*.sh /guiones/
