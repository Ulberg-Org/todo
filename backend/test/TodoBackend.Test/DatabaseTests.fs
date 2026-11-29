module TodoBackend.Test.DatabaseTests

open Expecto
open TodoBackend.Storage

[<Tests>]
let signInTests =
    testList
        "how the backend signs in to Postgres (D69, D101)"
        [
            test "with the Secret's password locally" {
                Expect.equal
                    (Database.SignIn.ofConnectionString "Host=todo-todo;Database=todo;Username=todo_app;Password=local")
                    Database.Password
                    "password"
            }

            test "as its Entra identity in Azure, where the connection string has no password" {
                Expect.equal
                    (Database.SignIn.ofConnectionString
                        "Host=psql-ulberg-dev.postgres.database.azure.com;Database=todo;Username=id-todo-backend-dev;Ssl Mode=Require")
                    Database.Entra
                    "Entra"
            }
        ]
