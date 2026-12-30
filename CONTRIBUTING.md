# Contributing to Xbox API

Thank you for your interest in contributing to Xbox API! This document provides guidelines for contributing to the project.

## 🤝 How to Contribute

### Reporting Issues

1. Check existing [issues](https://github.com/nathandace/xboxapi/issues) first
2. Create a detailed issue with:
   - Clear description of the problem
   - Steps to reproduce
   - Expected vs actual behavior
   - Environment details (.NET version, OS, etc.)

### Submitting Pull Requests

1. Fork the repository
2. Create a feature branch: `git checkout -b feature/amazing-feature`
3. Make your changes following our coding standards
4. Test your changes thoroughly
5. Commit with clear, descriptive messages
6. Push to your fork: `git push origin feature/amazing-feature`
7. Submit a pull request

## 🔧 Development Setup

1. **Prerequisites**
   - .NET 9 SDK

2. **Local Development**
   ```bash
   git clone https://github.com/nathandace/xboxapi.git
   cd xboxapi/XboxApi
   dotnet run
   ```
   Then open http://localhost:5000

3. **Testing**, from the repository folder
   ```bash
   dotnet test
   ```

## 📋 Coding Standards

### C# and JavaScript
- Follow existing code style and formatting
- Add XML documentation comments to C# methods
- Use meaningful variable and function names
- The page is plain HTML, CSS and JavaScript, with no build step

### Private Data
- Never commit `tokens.json` or `history.json`. They hold sign-ins and play history, and git ignores them
- Use made-up names, emails and gamertags in tests, examples and screenshots

### Commit Messages
- Use present tense: "Add feature" not "Added feature"
- Use imperative mood: "Move cursor to..." not "Moves cursor to..."
- Limit first line to 72 characters
- Reference issues and pull requests when applicable

### Testing
- Add a test that fails without your change. Microsoft and Xbox Live are stubbed, so no account is needed
- Try it with a real account too, because the stubs only know what Xbox did when they were written
- Verify Home Assistant integration still works
- Check that authentication flow works correctly

## 🎯 Areas Where We Need Help

- **WebSocket Support**: Real-time updates for Home Assistant
- **Monitoring**: Metrics for requests, memory and Xbox Live errors
- **Access Control**: An optional login, because anyone on the network can read the API
- **Multi-language Support**: For the web page

## 🏠 Home Assistant Specific

If contributing Home Assistant integrations:
- Test with actual HA installation
- Verify sensor availability during API failures
- Ensure dashboard cards render correctly
- Update `XboxApi/HomeAssist/home-assistant-rest-config.yaml` and its README if needed

## 🐛 Bug Reports

When reporting bugs, please include:
- The commit you are running (`git log -1 --oneline`)
- .NET version
- Operating system
- Home Assistant version (if applicable)
- Relevant log output
- Steps to reproduce

## 💡 Feature Requests

For feature requests:
- Explain the use case and benefit
- Consider backward compatibility
- Provide implementation suggestions if possible
- Check if it fits with the project's goals

## 🔒 Security

For security issues:
- **DO NOT** open a public issue
- Email security concerns privately
- Include detailed information about the vulnerability
- Allow time for fix before public disclosure

## 📜 Code of Conduct

- Be respectful and inclusive
- Help others learn and grow
- Focus on constructive feedback
- Maintain a positive environment

## 🙏 Recognition

Contributors will be:
- Listed in the README
- Credited in release notes for significant contributions
- Invited to join the core team for sustained contributions

## 📞 Getting Help

- Open an issue for bugs or feature requests
- Join discussions in existing issues
- Check the README for common setup issues

Thank you for helping make Xbox API better! 🎮