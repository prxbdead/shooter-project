using System;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class Shader : IDisposable
{
    public int Handle { get; private set; }

    public Shader(string vertexSrc, string fragmentSrc)
    {
        int vertexShader = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(vertexShader, vertexSrc);
        GL.CompileShader(vertexShader);
        CheckShaderCompile(vertexShader);

        int fragmentShader = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(fragmentShader, fragmentSrc);
        GL.CompileShader(fragmentShader);
        CheckShaderCompile(fragmentShader);

        Handle = GL.CreateProgram();
        GL.AttachShader(Handle, vertexShader);
        GL.AttachShader(Handle, fragmentShader);
        GL.LinkProgram(Handle);
        CheckProgramLink(Handle);

        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);
    }

    public void Use() => GL.UseProgram(Handle);
    public void SetInt(string name, int data) => GL.Uniform1(GL.GetUniformLocation(Handle, name), data);
    public void SetMatrix4(string name, Matrix4 data) => GL.UniformMatrix4(GL.GetUniformLocation(Handle, name), false, ref data);
    public void SetFloat(string name, float data) => GL.Uniform1(GL.GetUniformLocation(Handle, name), data);
    public void SetVector2(string name, Vector2 data) => GL.Uniform2(GL.GetUniformLocation(Handle, name), data);
    public void SetVector4(string name, Vector4 data) => GL.Uniform4(GL.GetUniformLocation(Handle, name), data);

    private void CheckShaderCompile(int shader)
    {
        GL.GetShader(shader, ShaderParameter.CompileStatus, out int success);
        if (success == 0) Console.WriteLine(GL.GetShaderInfoLog(shader));
    }

    private void CheckProgramLink(int program)
    {
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int success);
        if (success == 0) Console.WriteLine(GL.GetProgramInfoLog(program));
    }

    public void Dispose()
    {
        GL.DeleteProgram(Handle);
        GC.SuppressFinalize(this);
    }
}