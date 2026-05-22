using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace SimpleUITK
{
    /// <summary>
    /// Конфиг с данными для работы ViewManager
    /// </summary>
    [Serializable]
    public class ViewManagerConfig
    {
        [FormerlySerializedAs("hideViewOnRegistry")]
        [SerializeField] private bool _hideViewOnRegistry = true;
        
        [FormerlySerializedAs("throwException")]
        [SerializeField] private bool _throwException = true;
        
        [FormerlySerializedAs("logInitializeDispose")]
        [SerializeField] private bool _logInitializeDispose = true;
        
        [FormerlySerializedAs("logShowHide")]
        [SerializeField] private bool _logShowHide = true;
        
        [FormerlySerializedAs("logHideOnRegistry")]
        [SerializeField] private bool _logHideOnRegistry = true;
        
        /// <summary> При регистрации экрана в менеджере - он закрывается </summary>
        public bool HideViewOnRegistry => _hideViewOnRegistry;
        
        /// <summary> Выбрасывать ошибки через throw или сообщать о них через LogError? </summary>
        public bool ThrowException => _throwException;
        
        public bool LogInitializeDispose => _logInitializeDispose;
        
        public bool LogShowHide => _logShowHide;
        
        public bool LogHideOnRegistry => _logHideOnRegistry;
    }
}