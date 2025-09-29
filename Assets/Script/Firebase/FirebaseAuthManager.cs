using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Firebase;
using Firebase.Auth;
using Firebase.Extensions;
using TMPro;
using System.Text.RegularExpressions;

public class FirebaseAuthManager : MonoBehaviour
{
    [Header("Firebase")]
    public DependencyStatus dependencyStatus;
    public FirebaseAuth auth;
    public FirebaseUser user;

    [Header("Login")]
    public TMP_InputField emailLoginField;
    public TMP_InputField passwordLoginField;
    public TMP_Text loginErrorText;

    [Header("Registration")]
    public TMP_InputField nameRegisterField;
    public TMP_InputField emailRegisterField;
    public TMP_InputField passwordRegisterField;
    public TMP_InputField confirmPasswordRegisterField;
    public TMP_Text registerErrorText;

    [Header("Password Reset")]
    public TMP_InputField resetEmailField;
    public TMP_Text resetFeedbackText;

    private void Awake()
    {
        // Check Firebase dependencies
        FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
        {
            dependencyStatus = task.Result;
            if (dependencyStatus == DependencyStatus.Available)
            {
                InitializeFirebase();
            }
            else
            {
                Debug.LogError("Could not resolve Firebase dependencies: " + dependencyStatus);
            }
        });
    }

    private void InitializeFirebase()
    {
        auth = FirebaseAuth.DefaultInstance;
        auth.StateChanged += AuthStateChanged;
        AuthStateChanged(this, null);
    }

    private void AuthStateChanged(object sender, System.EventArgs e)
    {
        if (auth.CurrentUser != user)
        {
            bool signedIn = user != auth.CurrentUser && auth.CurrentUser != null;
            if (!signedIn && user != null)
            {
                Debug.Log("Signed out: " + user.UserId);
            }
            user = auth.CurrentUser;
            if (signedIn)
            {
                Debug.Log("Signed in: " + user.UserId);
            }
        }
    }

    // =========================
    // LOGIN
    // =========================
    public void LoginButton()
    {
        StartCoroutine(Login(emailLoginField.text, passwordLoginField.text));
    }

    private IEnumerator Login(string email, string password)
    {
        var loginTask = auth.SignInWithEmailAndPasswordAsync(email, password);

        yield return new WaitUntil(() => loginTask.IsCompleted);

        if (loginTask.Exception != null)
        {
            FirebaseException firebaseEx = loginTask.Exception.GetBaseException() as FirebaseException;
            AuthError errorCode = (AuthError)firebaseEx.ErrorCode;

            string message = "Login failed!";
            switch (errorCode)
            {
                case AuthError.InvalidEmail:
                    message = "Invalid email.";
                    break;
                case AuthError.WrongPassword:
                    message = "Wrong password.";
                    break;
                case AuthError.UserNotFound:
                    message = "Account does not exist.";
                    break;
            }
            loginErrorText.text = message;
        }
        else
        {
            user = loginTask.Result.User;
            Debug.LogFormat("User signed in successfully: {0} ({1})", user.DisplayName, user.Email);
            loginErrorText.text = "";
        }
    }

    // =========================
    // REGISTRATION
    // =========================
    public void RegisterButton()
    {
        StartCoroutine(Register(emailRegisterField.text, passwordRegisterField.text, nameRegisterField.text));
    }

    private IEnumerator Register(string email, string password, string username)
    {
        if (passwordRegisterField.text != confirmPasswordRegisterField.text)
        {
            registerErrorText.text = "Passwords do not match.";
            yield break;
        }

        var registerTask = auth.CreateUserWithEmailAndPasswordAsync(email, password);

        yield return new WaitUntil(() => registerTask.IsCompleted);

        if (registerTask.Exception != null)
        {
            FirebaseException firebaseEx = registerTask.Exception.GetBaseException() as FirebaseException;
            AuthError errorCode = (AuthError)firebaseEx.ErrorCode;

            string message = "Registration failed!";
            switch (errorCode)
            {
                case AuthError.InvalidEmail:
                    message = "Invalid email format.";
                    break;
                case AuthError.EmailAlreadyInUse:
                    message = "Email already in use.";
                    break;
                case AuthError.WeakPassword:
                    message = "Password is too weak.";
                    break;
            }
            registerErrorText.text = message;
        }
        else
        {
            user = registerTask.Result.User;
            UserProfile profile = new UserProfile { DisplayName = username };
            var profileTask = user.UpdateUserProfileAsync(profile);

            yield return new WaitUntil(() => profileTask.IsCompleted);

            if (profileTask.Exception != null)
            {
                registerErrorText.text = "Username set failed!";
            }
            else
            {
                Debug.Log("Registration successful, user: " + user.DisplayName);
                registerErrorText.text = "";
            }
        }
    }

    // =========================
    // PASSWORD RESET
    // =========================
    public void SendEmailForVerification()
    {
        if (user != null)
        {
            string email = user.Email;
            user.SendEmailVerificationAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsCompleted && !task.IsFaulted)
                {
                    Debug.Log("Verification email sent to: " + email);
                    UIManager.Instance.ShowVerificationResponse(true, email, "");
                }
                else
                {
                    string errorMsg = task.Exception?.GetBaseException().Message ?? "Unknown error";
                    UIManager.Instance.ShowVerificationResponse(false, email, errorMsg);
                }
            });
        }
    }

    public void SendPasswordResetEmail()
    {
        resetFeedbackText.text = "";
        string email = resetEmailField.text.Trim();

        if (string.IsNullOrEmpty(email))
        {
            resetFeedbackText.text = "Please enter your email.";
            return;
        }


        auth.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(task =>
        {
            if (task.IsCanceled || task.IsFaulted)
            {
                FirebaseException firebaseEx = task.Exception?.GetBaseException() as FirebaseException;
                AuthError errorCode = firebaseEx != null ? (AuthError)firebaseEx.ErrorCode : 0;

                switch (errorCode)
                {
                    case AuthError.InvalidEmail:
                        resetFeedbackText.text = "Invalid email format.";
                        break;
                    default:
                        resetFeedbackText.text = "Something went wrong. Please try again.";
                        break;
                }
            }
            else
            {
                resetFeedbackText.text = $"Reset email sent to {email}. Please check your inbox.";
            }
        });
    }
}
