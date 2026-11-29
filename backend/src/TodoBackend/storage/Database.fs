/// The database connection (Npgsql 10 with Npgsql.FSharp on top). Phase 1 only checks that it answers.
module TodoBackend.Storage.Database

open System
open System.Threading
open System.Threading.Tasks
open Azure.Core
open Azure.Identity
open Npgsql
open Npgsql.FSharp

/// How the service signs in (D69, D101), read from its connection string: locally it carries the password from the
/// Secret the platform creates; in Azure it has none, and the service signs in as its Entra workload identity.
type SignIn =
    | Password
    | Entra

module SignIn =
    let ofConnectionString (connectionString: string) =
        // The builder's Password is null when the string has none, hence Option.ofObj.
        NpgsqlConnectionStringBuilder(connectionString).Password
        |> Option.ofObj
        |> Option.map (fun _ -> Password)
        |> Option.defaultValue Entra

/// What Azure Database for PostgreSQL takes as the password from an Entra identity: a token for this scope.
let private postgresScope = "https://ossrdbms-aad.database.windows.net/.default"

/// Sets the data source up for `signIn`. With Entra, the workload identity Azure injects into the pod fetches a token,
/// which Npgsql uses as the password and renews well before it expires (Microsoft's .NET guidance).
let configure (signIn: SignIn) (source: NpgsqlDataSourceBuilder) =
    match signIn with
    | Password -> ()
    | Entra ->
        let credential = WorkloadIdentityCredential()

        source.UsePeriodicPasswordProvider(
            (fun _ cancellation ->
                ValueTask<string>(
                    task {
                        let! token =
                            credential.GetTokenAsync(TokenRequestContext [| postgresScope |], cancellation)

                        return token.Token
                    }
                )),
            TimeSpan.FromMinutes 30.0,
            TimeSpan.FromSeconds 10.0
        )
        |> ignore

/// Whether the database answers a trivial query as the app's own role. An unreachable database is an
/// expected failure, so the exception becomes a Result here, at the library boundary.
let ping (source: NpgsqlDataSource) (cancellation: CancellationToken) : Task<Result<unit, string>> =
    task {
        try
            let! _ =
                Sql.fromDataSource source
                |> Sql.cancellationToken cancellation
                |> Sql.query "select 1"
                |> Sql.executeRowAsync (fun read -> read.int "?column?")

            return Ok()
        with ex ->
            return Error ex.Message
    }
