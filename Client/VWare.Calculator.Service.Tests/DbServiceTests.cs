using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using VWare.Calculator.Service.Infrastructure;
using Xunit;

namespace VWare.Calculator.Service.Tests;

/// <summary>
/// Unit tests for DbService and DbContextScope - the database context management.
/// Tests that the new CreateDbContext() pattern properly disposes scopes.
/// </summary>
public class DbServiceTests
{
    #region DbContextScope Disposal Tests

    [Fact]
    public void DbContextScope_Dispose_DisposesUnderlyingScope()
    {
        // Arrange
        var scopeDisposed = false;
        var mockScope = new MockServiceScope(onDisposed: () => scopeDisposed = true);

        // Act - Use internal constructor for testing
        var dbContextScope = new DbContextScope(mockScope, null!);
        scopeDisposed.Should().BeFalse("scope should not be disposed yet");

        dbContextScope.Dispose();

        // Assert - scope should be disposed after Dispose() is called
        scopeDisposed.Should().BeTrue("scope should be disposed when DbContextScope is disposed");
    }

    [Fact]
    public void DbContextScope_MultipleScopes_EachDisposesIndependently()
    {
        // Arrange
        var disposeCount = 0;
        var mockScope1 = new MockServiceScope(onDisposed: () => Interlocked.Increment(ref disposeCount));
        var mockScope2 = new MockServiceScope(onDisposed: () => Interlocked.Increment(ref disposeCount));

        var scope1 = new DbContextScope(mockScope1, null!);
        var scope2 = new DbContextScope(mockScope2, null!);

        // Act - Dispose in nested order
        disposeCount.Should().Be(0, "no scopes disposed yet");

        scope2.Dispose();
        disposeCount.Should().Be(1, "one scope disposed after inner dispose");

        scope1.Dispose();
        disposeCount.Should().Be(2, "both scopes should be disposed");
    }

    [Fact]
    public void DbContextScope_DoubleDispose_DoesNotThrow()
    {
        // Arrange
        var disposeCount = 0;
        var mockScope = new MockServiceScope(onDisposed: () => Interlocked.Increment(ref disposeCount));

        // Act - Dispose twice
        var scope = new DbContextScope(mockScope, null!);
        scope.Dispose();

        var ex = Record.Exception(() => scope.Dispose());

        // Assert - Second dispose should not throw
        ex.Should().BeNull("double dispose should be safe");
        disposeCount.Should().Be(1, "scope should only be disposed once");
    }

    [Fact]
    public void DbContextScope_Context_ReturnsProvidedContext()
    {
        // Arrange
        var mockScope = new MockServiceScope();

        // Act
        var scope = new DbContextScope(mockScope, null!);

        // Assert - Context should be what was provided (null in this test)
        scope.Context.Should().BeNull();
    }

    #endregion

    #region Helper Classes

    private class MockServiceScope : IServiceScope
    {
        private readonly Action? _onDisposed;
        private bool _disposed;

        public MockServiceScope(Action? onDisposed = null)
        {
            _onDisposed = onDisposed;
            // Create a minimal service provider
            var services = new ServiceCollection();
            ServiceProvider = services.BuildServiceProvider();
        }

        public IServiceProvider ServiceProvider { get; }

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _onDisposed?.Invoke();
            }
        }
    }

    #endregion
}
