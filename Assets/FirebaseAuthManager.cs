//using Firebase;
//using Firebase.Auth;
using UnityEngine;
using System;
using System.Collections;

public class FirebaseAuthManager : Singleton<FirebaseAuthManager>
{
  //  private FirebaseAuth auth;
  //  private FirebaseUser user;
    public bool IsInitialized { get; private set; } = false;

  //  public event Action<FirebaseUser> OnUserAuthenticated;

    void Start()
    {
       // StartCoroutine(InitializeFirebase());
    }

    /*
    private IEnumerator InitializeFirebase()
    {
        Debug.LogWarning("<color=yellow>Inicializando Firebase Authentication...</color>");

        var checkDependenciesTask = FirebaseApp.CheckAndFixDependenciesAsync();
        yield return new WaitUntil(() => checkDependenciesTask.IsCompleted);

        if (checkDependenciesTask.Result == DependencyStatus.Available)
        {
            Debug.Log("<color=blue>[DEBUG] Dependências do Firebase estão OK.</color>");

            FirebaseApp app = FirebaseApp.DefaultInstance;

            if (app == null)
            {
                Debug.LogError("<color=red>[DEBUG] Erro: FirebaseApp.DefaultInstance é NULL!</color>");
                yield break;
            }

            Debug.Log("<color=blue>[DEBUG] FirebaseApp carregado com sucesso.</color>");

            //Definindo a API Key manualmente
            app.Options.ApiKey = "AIzaSyDpniPWzYNTy0F1b9ETquWm7f72bUlslpg";
            Debug.Log($"<color=blue>[DEBUG] API Key definida: {app.Options.ApiKey}</color>");

            auth = FirebaseAuth.DefaultInstance;

            if (auth == null)
            {
                Debug.LogError("<color=red>[DEBUG] Erro: FirebaseAuth.DefaultInstance é NULL!</color>");
                yield break;
            }

            IsInitialized = true;

            Debug.LogWarning("<color=green>🔥 Firebase Authentication Inicializado</color>");

            auth.StateChanged += AuthStateChanged;

            // Teste de login com usuário de teste
            StartCoroutine(SignInUser("test3@gmail.com", "test123"));
        }
        else
        {
            Debug.LogError($"<color=red>[DEBUG] Erro ao inicializar Firebase Authentication: {checkDependenciesTask.Result}</color>");
        }
    }

    
    private void AuthStateChanged(object sender, EventArgs eventArgs)
    {
        if (auth.CurrentUser != user)
        {
            bool signedIn = auth.CurrentUser != null && auth.CurrentUser.IsValid();
            if (!signedIn && user != null)
            {
                Debug.LogWarning($"Usuário {user.UserId} deslogado.");
            }

            user = auth.CurrentUser;

            if (signedIn)
            {
                Debug.LogWarning($"Usuário logado: {user.UserId}");
            }
        }
    }

    public IEnumerator CreateUser(string email, string password)
    {
        Debug.Log($"<color=blue>[DEBUG] Tentando criar usuário com email: {email}</color>");

        if (!IsInitialized || auth == null)
        {
            Debug.LogError("Firebase Auth não inicializado.");
            yield break;
        }

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            Debug.LogError("Erro: E-mail ou senha não podem estar vazios.");
            yield break;
        }

        var userCredentialTask = auth.CreateUserWithEmailAndPasswordAsync(email, password);
        yield return new WaitUntil(() => userCredentialTask.IsCompleted);

        if (userCredentialTask.Exception != null)
        {
            Debug.LogError($"<color=red>[DEBUG] Erro ao criar usuário: {userCredentialTask.Exception}</color>");
            HandleAuthError(userCredentialTask.Exception);
            yield break;
        }

        user = userCredentialTask.Result.User;
        Debug.LogWarning($"Usuário criado com sucesso: {user.Email} ({user.UserId})");

        OnUserAuthenticated?.Invoke(user);
    }
    
    public IEnumerator SignInUser(string email, string password)
    {
        Debug.Log($"<color=blue>[DEBUG] Tentando logar usuário com email: {email}</color>");

        if (!IsInitialized || auth == null)
        {
            Debug.LogError("Firebase Auth não inicializado.");
            yield break;
        }

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
        {
            Debug.LogError("Erro: E-mail ou senha não podem estar vazios.");
            yield break;
        }

        var userCredentialTask = auth.SignInWithEmailAndPasswordAsync(email, password);
        yield return new WaitUntil(() => userCredentialTask.IsCompleted);

        if (userCredentialTask.Exception != null)
        {
            Debug.LogError($"<color=red>[DEBUG] Erro ao logar usuário: {userCredentialTask.Exception}</color>");
            HandleAuthError(userCredentialTask.Exception);
            yield break;
        }

        user = userCredentialTask.Result.User;
        Debug.LogWarning($"Usuário logado com sucesso: {user.Email} ({user.UserId})");

        OnUserAuthenticated?.Invoke(user);
    }

    public void RegistrarProfessor(string email, string senha)
    {
        StartCoroutine(CreateUser(email, senha));
    }

    public void LogarProfessor(string email, string senha)
    {
        StartCoroutine(SignInUser(email, senha));
    }

    public void Logout()
    {
        if (!IsInitialized || auth == null)
        {
            Debug.LogError("<color=red>Erro: FirebaseAuth não inicializado.</color>");
            return;
        }

        auth.SignOut();
        Debug.Log("<color=yellow>Usuário deslogado</color>");
    }

    private void HandleAuthError(AggregateException authException)
    {
        Debug.LogError("<color=red>[DEBUG] Capturando erro de autenticação...</color>");
        foreach (var exception in authException.InnerExceptions)
        {
            Debug.LogError($"<color=red>[DEBUG] Exceção encontrada: {exception}</color>");

            if (exception is FirebaseException firebaseEx)
            {
                AuthError errorCode = (AuthError)firebaseEx.ErrorCode;
                Debug.LogError($"Erro de autenticação: {DefineLoginErrorMessage(errorCode)}");
            }
        }
    }

    private string DefineLoginErrorMessage(AuthError errorCode)
    {
        Debug.LogWarning($"[DEBUG] Código de erro Firebase: {errorCode}");
        return errorCode switch
        {
            AuthError.None => "Nenhum erro ocorreu.",
            AuthError.Unimplemented => "A operação não foi implementada.",
            AuthError.Failure => "Falha desconhecida.",
            AuthError.InvalidCustomToken => "Token personalizado inválido.",
            AuthError.CustomTokenMismatch => "O token personalizado não corresponde ao esperado.",
            AuthError.InvalidCredential => "Credencial inválida.",
            AuthError.UserDisabled => "Usuário desativado.",
            AuthError.AccountExistsWithDifferentCredentials => "Já existe uma conta com credenciais diferentes.",
            AuthError.OperationNotAllowed => "Operação não permitida.",
            AuthError.EmailAlreadyInUse => "O e-mail já está em uso.",
            AuthError.RequiresRecentLogin => "É necessário um login recente.",
            AuthError.CredentialAlreadyInUse => "Esta credencial já está sendo usada.",
            AuthError.InvalidEmail => "O e-mail fornecido não é válido.",
            AuthError.WrongPassword => "Senha incorreta.",
            AuthError.TooManyRequests => "Muitas tentativas de login. Tente novamente mais tarde.",
            AuthError.UserNotFound => "Usuário não encontrado.",
            AuthError.ProviderAlreadyLinked => "O provedor já está vinculado à conta.",
            AuthError.NoSuchProvider => "Provedor não encontrado.",
            AuthError.InvalidUserToken => "Token de usuário inválido.",
            AuthError.UserTokenExpired => "Token de usuário expirado.",
            AuthError.NetworkRequestFailed => "Erro de rede. Verifique sua conexão com a internet.",
            AuthError.InvalidApiKey => "Chave da API inválida.",
            AuthError.AppNotAuthorized => "O aplicativo não está autorizado a usar Firebase Authentication.",
            AuthError.UserMismatch => "Usuário não corresponde ao esperado.",
            AuthError.WeakPassword => "A senha é muito fraca.",
            AuthError.NoSignedInUser => "Nenhum usuário autenticado.",
            AuthError.ApiNotAvailable => "A API não está disponível.",
            AuthError.ExpiredActionCode => "Código de ação expirado.",
            AuthError.InvalidActionCode => "Código de ação inválido.",
            AuthError.InvalidMessagePayload => "Carga de mensagem inválida.",
            AuthError.InvalidPhoneNumber => "Número de telefone inválido.",
            AuthError.MissingPhoneNumber => "Número de telefone ausente.",
            AuthError.InvalidRecipientEmail => "E-mail do destinatário inválido.",
            AuthError.InvalidSender => "Remetente inválido.",
            AuthError.InvalidVerificationCode => "Código de verificação inválido.",
            AuthError.InvalidVerificationId => "ID de verificação inválido.",
            AuthError.MissingVerificationCode => "Código de verificação ausente.",
            AuthError.MissingVerificationId => "ID de verificação ausente.",
            AuthError.MissingEmail => "O campo de e-mail está vazio.",
            AuthError.MissingPassword => "O campo de senha está vazio.",
            AuthError.QuotaExceeded => "Cota de requisições excedida. Tente mais tarde.",
            AuthError.RetryPhoneAuth => "Tente autenticar por telefone novamente.",
            AuthError.SessionExpired => "Sessão expirada.",
            AuthError.AppNotVerified => "Aplicativo não verificado.",
            AuthError.AppVerificationFailed => "Falha na verificação do aplicativo.",
            AuthError.CaptchaCheckFailed => "Falha na verificação do CAPTCHA.",
            AuthError.InvalidAppCredential => "Credencial do aplicativo inválida.",
            AuthError.MissingAppCredential => "Credencial do aplicativo ausente.",
            AuthError.InvalidClientId => "ID do cliente inválido.",
            AuthError.InvalidContinueUri => "URI de continuação inválida.",
            AuthError.MissingContinueUri => "URI de continuação ausente.",
            AuthError.KeychainError => "Erro no keychain.",
            AuthError.MissingAppToken => "Token do aplicativo ausente.",
            AuthError.MissingIosBundleId => "Bundle ID do iOS ausente.",
            AuthError.NotificationNotForwarded => "Notificação não encaminhada.",
            AuthError.UnauthorizedDomain => "Domínio não autorizado.",
            AuthError.WebContextAlreadyPresented => "O contexto da web já foi apresentado.",
            AuthError.WebContextCancelled => "O contexto da web foi cancelado.",
            AuthError.DynamicLinkNotActivated => "O link dinâmico não foi ativado.",
            AuthError.Cancelled => "Operação cancelada pelo usuário.",
            AuthError.InvalidProviderId => "ID do provedor inválido.",
            AuthError.WebInternalError => "Erro interno na autenticação web.",
            AuthError.WebStorateUnsupported => "Armazenamento web não suportado.",
            AuthError.TenantIdMismatch => "ID de locatário não corresponde.",
            AuthError.UnsupportedTenantOperation => "Operação de locatário não suportada.",
            AuthError.InvalidLinkDomain => "Domínio do link inválido.",
            AuthError.RejectedCredential => "Credencial rejeitada.",
            AuthError.PhoneNumberNotFound => "Número de telefone não encontrado.",
            AuthError.InvalidTenantId => "ID de locatário inválido.",
            AuthError.MissingClientIdentifier => "Identificador do cliente ausente.",
            AuthError.MissingMultiFactorSession => "Sessão multifator ausente.",
            AuthError.MissingMultiFactorInfo => "Informação multifator ausente.",
            AuthError.InvalidMultiFactorSession => "Sessão multifator inválida.",
            AuthError.MultiFactorInfoNotFound => "Informação multifator não encontrada.",
            AuthError.AdminRestrictedOperation => "Operação restrita pelo administrador.",
            AuthError.UnverifiedEmail => "E-mail não verificado.",
            AuthError.SecondFactorAlreadyEnrolled => "Segundo fator já cadastrado.",
            AuthError.MaximumSecondFactorCountExceeded => "Máximo de segundos fatores excedido.",
            AuthError.UnsupportedFirstFactor => "Primeiro fator não suportado.",
            AuthError.EmailChangeNeedsVerification => "Mudança de e-mail requer verificação.",
            _ => "Erro desconhecido ao realizar login."
        };
    }


    private void OnDestroy()
    {
        if (auth != null)
        {
            auth.StateChanged -= AuthStateChanged;
        }
    }*/
}
