# TODO 11. Two programs in one file: the web app, and the console program
# that sets the database up.
#   docker build --target web -t payroll-web .
#
# ---- Stage 1: the workshop. The SDK compiles; it is never delivered ----
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source

# The project files first, then "restore": this layer is made again only
# when a PACKAGE changes, not each time you change a line of C#
COPY src/Payroll.Cli/Payroll.Cli.csproj src/Payroll.Cli/
COPY src/Payroll.Data/Payroll.Data.csproj src/Payroll.Data/
COPY src/Payroll.Domain/Payroll.Domain.csproj src/Payroll.Domain/
COPY src/Payroll.Hosting/Payroll.Hosting.csproj src/Payroll.Hosting/
COPY src/Payroll.Mail/Payroll.Mail.csproj src/Payroll.Mail/
COPY src/Payroll.Mvc/Payroll.Mvc.csproj src/Payroll.Mvc/
COPY src/Payroll.Reports/Payroll.Reports.csproj src/Payroll.Reports/
COPY src/Payroll.Storage/Payroll.Storage.csproj src/Payroll.Storage/
# (--mount=type=cache: the packages stay on YOUR computer between builds.
# With slow internet that is the difference between minutes and seconds.)
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet restore src/Payroll.Mvc && dotnet restore src/Payroll.Cli

COPY src/ src/
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Payroll.Mvc -c Release --no-restore -o /out/web \
    && dotnet publish src/Payroll.Cli -c Release --no-restore -o /out/cli

# ---- Stage 2: what both programs need. No SDK, no source code ----
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
# /data: uploads, payslips. The other: the keys that sign the cookies.
# Both are volumes (compose.yaml), and must belong to the app's user.
RUN mkdir -p /data /home/app/.aspnet/DataProtection-Keys \
    && chown -R $APP_UID /data /home/app/.aspnet
ENV Documents__Folder=/data/documents Mail__Folder=/data/mail
# From here on not "root": whoever breaks into the app is nobody special
USER $APP_UID

# ---- The console program: docker compose run --rm cli users list ----
FROM runtime AS cli
ENV Payroll__HistoryFolder=/data/history
COPY --from=build /out/cli .
ENTRYPOINT ["dotnet", "Payroll.Cli.dll"]

# ---- The web app. .NET's images listen on port 8080 ----
FROM runtime AS web
EXPOSE 8080
COPY --from=build /out/web .
ENTRYPOINT ["dotnet", "Payroll.Mvc.dll"]
