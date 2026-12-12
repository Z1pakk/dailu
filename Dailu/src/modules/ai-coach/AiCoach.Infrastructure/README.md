### Database

```bash
# Create migration
dotnet ef migrations add InitialCreate --context AiCoachDbContext -o Database/Migrations

# Update database
dotnet ef database update --context AiCoachDbContext

# Remove last migration
dotnet ef migrations remove --context AiCoachDbContext
```