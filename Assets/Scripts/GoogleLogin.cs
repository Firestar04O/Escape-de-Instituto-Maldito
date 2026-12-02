
using System.Threading.Tasks;
using System;
using UnityEngine;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;

public class GoogleLogin : MonoBehaviour
{
    public string Status { get; private set; } = string.Empty;
    private bool isBusy;

public async Task<bool> IniciarSesionAsync()
    {
        if (isBusy) return false;

        isBusy = true;
        Status = "Preparando el inicio de sesión...";

        IPlayerAccountService playerAccounts = null;
        var signInConfirmation = new TaskCompletionSource<bool>();
        Action onSignedIn = () => signInConfirmation.TrySetResult(true);
        Action<Unity.Services.Core.RequestFailedException> onSignInFailed =
            error => signInConfirmation.TrySetException(error);
        bool subscribed = false;

        try
        {
            // Solo inicia los servicios. No crea antes una sesión incógnita.
            await SchoolEscape.Multiplayer.SchoolEscapeNetworkBootstrap.EnsureUnityServicesInitializedAsync();
            playerAccounts = PlayerAccountService.Instance;
            Status = "Se abrirá Unity; elige Google en la página.";

            if (!playerAccounts.IsSignedIn)
            {
                playerAccounts.SignedIn += onSignedIn;
                playerAccounts.SignInFailed += onSignInFailed;
                subscribed = true;

                await playerAccounts.StartSignInAsync();

                if (!playerAccounts.IsSignedIn && string.IsNullOrEmpty(playerAccounts.AccessToken))
                {
                    Status = "Esperando la confirmación de Unity...";
                    Task completed = await Task.WhenAny(
                        signInConfirmation.Task,
                        Task.Delay(TimeSpan.FromMinutes(2)));

                    if (completed != signInConfirmation.Task)
                    {
                        throw new TimeoutException(
                            "Unity no confirmó el regreso desde el navegador. Vuelve al juego y prueba otra vez.");
                    }

                    await signInConfirmation.Task;
                }
            }

            string accessToken = playerAccounts.AccessToken;
            if (string.IsNullOrEmpty(accessToken))
                throw new InvalidOperationException(
                    "Unity confirmó el inicio, pero no entregó el token. Revisa la configuración de Unity Player Accounts.");

            // Este inicio abre el perfil ya asociado a Unity Player Accounts,
            // o crea uno nuevo. No intenta vincularlo al perfil incógnito.
            if (AuthenticationService.Instance.IsSignedIn)
                AuthenticationService.Instance.SignOut(false);

            Status = "Entrando a tu perfil...";
            await AuthenticationService.Instance.SignInWithUnityAsync(accessToken);

            Status = "¡Iniciaste sesión con tu cuenta!";
            Debug.Log("[GoogleLogin] Inicio de sesión con Unity Player Accounts completado.");
            return true;
        }
        catch (OperationCanceledException)
        {
            Status = "Inicio de sesión cancelado.";
            return false;
        }
        catch (Exception error)
        {
            Status = "No se pudo iniciar sesión. Revisa la conexión y vuelve a intentarlo.";
            Debug.LogError("[GoogleLogin] " + error);
            return false;
        }
        finally
        {
            if (subscribed && playerAccounts != null)
            {
                playerAccounts.SignedIn -= onSignedIn;
                playerAccounts.SignInFailed -= onSignInFailed;
            }

            isBusy = false;
        }
    }

public async void IniciarSesion()
    {
        await IniciarSesionAsync();
    }

public void CerrarSesion()
    {
        if (isBusy)
            throw new InvalidOperationException("Espera a que termine el inicio de sesión.");

        // Detiene las consultas sociales antes de que SignOut invalide Friends Service.
        SchoolEscape.Multiplayer.SchoolEscapeSocialServices.Instance?.ResetFriendsForSignedOutUser();

        if (AuthenticationService.Instance.IsSignedIn)
            AuthenticationService.Instance.SignOut(true);

        PlayerAccountService.Instance.SignOut();
        Status = "Sesión cerrada.";
        Debug.Log("[GoogleLogin] Sesión cerrada.");
    }


}