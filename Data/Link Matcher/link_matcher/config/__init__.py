"""
Configuration management for Link Matcher

Loads configuration from JSON files in the config directory.
"""

from .loader import ConfigLoader, get_config

__all__ = ['ConfigLoader', 'get_config']
