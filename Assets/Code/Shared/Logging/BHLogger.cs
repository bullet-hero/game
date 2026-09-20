using System;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace BH.Shared.Logging
{
    public static class BHLogger
    {
	    private static readonly ILogger DefaultLogger = Debug.unityLogger;
	    // ONE BUILDER PER THREAD, NOT ONE PER PROCESS. Several writers are already off the main thread -
	    // the save path's own format sweep and the backup rotation both log from the pool - and a shared
	    // builder with no synchronization interleaves two messages into one or throws inside
	    // StringBuilder while it grows. [ThreadStatic] costs one null check per line; a lock would
	    // serialize every thread that logs, for nothing.
	    [ThreadStatic] private static StringBuilder _builder;

	    private static StringBuilder Builder => _builder ??= new StringBuilder(1024);
	    
	    // add message, nice reading in Editor
	    private static void AppendMessageEditor(object objMessage)
	    {
		    Builder.Append(objMessage);
	    }
	    
	    // add message, nice reading in Runtime.
	    // Primary - for Android LogCat, it doesn't support \n
	    private static void AppendMessageRuntime(object objMessage)
	    {
		    // Important allocation, anyway inside Debug.Log and Builder.Append(object) happens same 
		    var strMessage = objMessage.ToString();
		    var lengthMinusOne = strMessage.Length - 1;

		    for (var i = 0; i <= lengthMinusOne; i++)
		    {
			    const char nextChar = '\n';
			    const char returnChar = '\r';
			    const char spaceChar = ' ';
			    
			    var current = strMessage[i];

			    if (i < lengthMinusOne) // 2
			    {
				    switch (current)
				    {
					    case nextChar:
						    Builder.Append(spaceChar);
						    break;
					    case returnChar when strMessage[i + 1] == nextChar:
						    Builder.Append(spaceChar);
						    i++;
						    break;
					    default:
						    Builder.Append(current);
						    break;
				    }
			    }
			    else // 1
			    {
				    Builder.Append(current == nextChar ? spaceChar : current);
			    }
		    }
	    }
	    
		private static void LogInternal(object objMessage, LogType logType, 
			Object context, string memberNameManual, string memberName)
		{
			Builder.Clear();
			
			var typeName = string.IsNullOrEmpty(memberNameManual) ? memberName : memberNameManual;
			
#if UNITY_EDITOR
			// objMessage = $"[<b><color=#{hexColor}>{typeName}</color></b>]: {message}";
			
			// Support for RichText exists only in UnityEditor, therefore for Android.LogCat and Server it doesn't make sense
			var hexColor = ColorNameCache.GetRandomHexColor(typeName);
			Builder.Append("[<b><color=");
			Builder.Append(hexColor);
			Builder.Append('>');
			Builder.Append(typeName);
			Builder.Append("</color></b>]: ");
#else
			// objMessage = $"[{typeName}]: {message}";

			Builder.Append('[');
			Builder.Append(typeName);
			Builder.Append("]: ");
#endif

			if (objMessage != null)
			{
#if UNITY_EDITOR
				AppendMessageEditor(objMessage);
#else
				AppendMessageRuntime(objMessage);
#endif
			}
			else
			{
				Builder.Append(memberName);
			}
			
			objMessage = Builder.ToString();
			DefaultLogger.Log(logType, objMessage, context);
		}

		private static void LogInternal(StringBuilder builderMessage, LogType logType, 
			Object context, string memberNameManual, string memberName)
		{
			if (builderMessage == null) return;
			
			var objMessage = builderMessage.ToString();
			LogInternal(objMessage, logType, context, memberNameManual, memberName);
		}
		
		// object (string)
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Log<T>(object message, Object context = null, string memberNameManual = "")
			=> LogInternal(message, LogType.Log, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Log(object message, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(message, LogType.Log, context, memberNameManual, memberName);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogWarning<T>(object message, Object context = null, string memberNameManual = "")
		=> LogInternal(message, LogType.Warning, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogWarning(object message, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(message, LogType.Warning, context, memberNameManual, memberName);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogError<T>(object message, Object context = null, string memberNameManual = "")
		=> LogInternal(message, LogType.Error, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogError(object message, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(message, LogType.Error, context, memberNameManual, memberName);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogException<T>(Exception exception, Object context = null, string memberNameManual = "")
		=> LogInternal(exception, LogType.Exception, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogException(Exception exception, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(exception, LogType.Exception, context, memberNameManual, memberName);
		
		// StringBuilder
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Log<T>(StringBuilder builder, Object context = null, string memberNameManual = "")
			=> LogInternal(builder, LogType.Log, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void Log(StringBuilder builder, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(builder, LogType.Log, context, memberNameManual, memberName);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogWarning<T>(StringBuilder builder, Object context = null, string memberNameManual = "")
			=> LogInternal(builder, LogType.Warning, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogWarning(StringBuilder builder, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(builder, LogType.Warning, context, memberNameManual, memberName);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogError<T>(StringBuilder builder, Object context = null, string memberNameManual = "")
			=> LogInternal(builder, LogType.Error, context, memberNameManual, typeof(T).Name);
		
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static void LogError(StringBuilder builder, Object context = null, 
			string memberNameManual = "", [CallerMemberName] string memberName = "")
			=> LogInternal(builder, LogType.Error, context, memberNameManual, memberName);
    }
}