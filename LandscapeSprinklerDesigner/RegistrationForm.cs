using LandscapeSprinklerDesigner.Service;
using LandscapeSprinklerDesigner.Utils;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TNT.Services.Models;
using TNT.Services.Models.Dto;

namespace LandscapeSprinklerDesigner;

public partial class RegistrationForm : Form
{
  private readonly CancellationTokenSource _loadCts = new();
  private bool _isRegistering;

  public RegistrationForm()
  {
    InitializeComponent();
    System.Windows.Forms.Application.Idle += Application_Idle;
    this.ActiveControl = panelDetail;
  }

  private bool HasLicenseInput =>
    !string.IsNullOrWhiteSpace(RegistrationKey.Text) &&
    RegistrationKey.Text != RegistrationKey.WaterMarkText;

  protected void Application_Idle(object? sender, EventArgs e)
  {
    RegisterButton.Enabled = !_isRegistering && HasLicenseInput;
  }

  private void ImportButton_Click(object? sender, EventArgs e)
  {
    using var ofd = new OpenFileDialog
    {
      Title = "Import License Key",
      Filter = "License Files (*.lic;*.key)|*.lic;*.key|All Files (*.*)|*.*",
      DefaultExt = "lic",
      RestoreDirectory = true
    };

    if (ofd.ShowDialog(this) == DialogResult.OK)
    {
      try
      {
        var content = File.ReadAllText(ofd.FileName).ReplaceLineEndings(Environment.NewLine);
        RegistrationKey.Text = content;
        RegistrationKey.ForeColor = string.IsNullOrWhiteSpace(content)
          ? RegistrationKey.WaterMarkColor
          : RegistrationKey.TextColor;
      }
      catch (Exception ex)
      {
        MessageBox.Show(this, $"Unable to read license file: {ex.Message}", "Import Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
  }

  private async void RegisterButton_Click(object? sender, EventArgs e)
  {
    _isRegistering = true;
    RegisterButton.Enabled = false;
    ImportButton.Enabled = false;
    UseWaitCursor = true;

    try
    {
      var encryptedText = RegistrationKey.Text.Trim();
      var licenseKey = FileUtil.DecryptLicenseKey(encryptedText);
      var response = await Task.Run(() => TntService.RegisterLicenseResponse(licenseKey));
      if (IsDisposed) return;

      if (response == null || !response.IsSuccess || response.Data == null)
      {
        var errorMsg = response?.ErrorCode switch
        {
          ErrorCode.LicenseAlreadyRegistered =>
            "A license can only be used to register the application once." +
            $"{Environment.NewLine}{Environment.NewLine}" +
            "If you believe this is an error, please contact Tripp'n Technology.",
          ErrorCode.LicenseExpired => "This license has expired.",
          ErrorCode.LicenseeNotFound => "The license could not be found.",
          ErrorCode.ApplicationNotFound => "The application could not be found.",
          ErrorCode.Unauthorized => "Authorization failed. Please verify your license key is valid.",
          ErrorCode.InvalidRequest => "The registration request was invalid.",
          _ => !string.IsNullOrWhiteSpace(response?.Message)
            ? response.Message
            : "Unable to retrieve license information from the server."
        };
        MessageBox.Show(this, errorMsg, "Registration Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      var licenseeInfo = response.Data;
      if (!FileUtil.IsLicenseValid(licenseeInfo))
      {
        MessageBox.Show(this, $"This license expired on {licenseeInfo.ValidUntil.LocalDateTime}.", "License Expired", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      _loadCts.Cancel();
      FileUtil.SaveLicenseKey(encryptedText);
      FileUtil.SaveLicenseInfo(licenseeInfo);
      TntService.ResetAuthClient();
      TntService.PublishLicenseeInfo(licenseeInfo);
      SetLicenseDetails(licenseeInfo);

      var msg = new StringBuilder();
      msg.AppendLine("Successfully Registered");
      msg.AppendLine($"To: {licenseeInfo.Name}");
      msg.AppendLine($"Until: {licenseeInfo.ValidUntil.LocalDateTime}");
      MessageBox.Show(this, msg.ToString(), "Registration Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);

      DialogResult = DialogResult.OK;
      Close();
    }
    catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException or ArgumentException)
    {
      if (!IsDisposed)
      {
        MessageBox.Show(this, "The license key is invalid or corrupted.", "Registration Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
    catch (Exception ex)
    {
      if (!IsDisposed)
      {
        MessageBox.Show(this, ex.Message, "Registration Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
      }
    }
    finally
    {
      _isRegistering = false;
      if (!IsDisposed)
      {
        UseWaitCursor = false;
        ImportButton.Enabled = true;
        RegisterButton.Enabled = HasLicenseInput;
      }
    }
  }

  private void SetLicenseDetails(LicenseeInfoDto? licenseeInfo)
  {
    if (IsDisposed || !IsHandleCreated) return;

    void Apply()
    {
      if (IsDisposed) return;
      labelIssuedTo.Text = licenseeInfo?.Name ?? string.Empty;
      labelValidUntil.Text = licenseeInfo?.ValidUntil.LocalDateTime.ToString() ?? string.Empty;
    }

    if (labelIssuedTo.InvokeRequired)
    {
      labelIssuedTo.BeginInvoke(Apply);
    }
    else
    {
      Apply();
    }
  }

  private void RegistrationForm_Load(object sender, EventArgs e)
  {
    SetLicenseDetails(FileUtil.GetLicenseeInfo());

    var token = _loadCts.Token;
    Task.Run(() =>
    {
      if (token.IsCancellationRequested) return;
      var response = TntService.GetLicenseInfoResponse();
      if (token.IsCancellationRequested) return;
      if (response != null && response.IsSuccess && response.Data != null)
      {
        FileUtil.SaveLicenseInfo(response.Data);
        TntService.PublishLicenseeInfo(response.Data);
        SetLicenseDetails(response.Data);
      }
    }, token);
  }
}
