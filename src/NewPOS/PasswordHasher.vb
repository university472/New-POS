Imports System.Security.Cryptography

''' <summary>PBKDF2-SHA256 password hashing. Stored as "iterations:salt:hash" (Base64).</summary>
Public Module PasswordHasher

    Private Const Iterations As Integer = 100000

    Public Function Hash(password As String) As String
        Dim salt = RandomNumberGenerator.GetBytes(16)
        Dim key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32)
        Return $"{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(key)}"
    End Function

    Public Function Verify(password As String, stored As String) As Boolean
        If String.IsNullOrEmpty(stored) Then Return False
        Dim parts = stored.Split(":"c)
        If parts.Length <> 3 Then Return False

        Dim iter As Integer
        If Not Integer.TryParse(parts(0), iter) Then Return False
        Dim salt = Convert.FromBase64String(parts(1))
        Dim expected = Convert.FromBase64String(parts(2))
        Dim actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iter, HashAlgorithmName.SHA256, expected.Length)

        ' constant-time comparison
        Dim diff = 0
        For i = 0 To expected.Length - 1
            diff = diff Or (CInt(expected(i)) Xor CInt(actual(i)))
        Next
        Return diff = 0
    End Function

End Module
