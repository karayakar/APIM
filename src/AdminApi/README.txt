sqlite3 ayla_apim.db < seed-sql.txt


git rm -r src/Gateway.Data/Migrations  # (varsa)
dotnet ef migrations add Init --project src/Gateway.Data --startup-project src/GatewayHost
dotnet ef database update --project src/Gateway.Data --startup-project src/GatewayHost
