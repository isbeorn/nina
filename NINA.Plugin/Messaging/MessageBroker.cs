#region "copyright"

/*
    Copyright © 2016 - 2027 Stefan Berg <isbeorn86+NINA@googlemail.com> and the N.I.N.A. contributors

    This file is part of N.I.N.A. - Nighttime Imaging 'N' Astronomy.

    This Source Code Form is subject to the terms of the Mozilla Public
    License, v. 2.0. If a copy of the MPL was not distributed with this
    file, You can obtain one at http://mozilla.org/MPL/2.0/.
*/

#endregion "copyright"

using NINA.Plugin.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NINA.Plugin.Messaging {
    public class MessageBroker : IMessageBroker {
        private readonly Dictionary<string, List<ISubscriber>> subscribers = new Dictionary<string, List<ISubscriber>>();
        private readonly object lockObj = new object();

        public async Task Publish(IMessage message) {
            if (message == null || string.IsNullOrEmpty(message.Topic)) { 
                throw new ArgumentException("Message or message topic cannot be null.");
            }

            List<ISubscriber> handlers;
            lock (lockObj) {
                if (!subscribers.TryGetValue(message.Topic, out handlers)) {
                    return;
                }
                handlers = new List<ISubscriber>(handlers);
            }

            var tasks = new List<Task>();
            foreach (var handler in handlers) {
                tasks.Add(handler.OnMessageReceived(message));
            }
            await Task.WhenAll(tasks);
        }

        public void Subscribe(string topic, ISubscriber subscriber) {
            if (string.IsNullOrEmpty(topic) || subscriber == null) { 
                throw new ArgumentException("Topic or subscriber cannot be null.");
            }

            lock (lockObj) {
                if (!subscribers.ContainsKey(topic)) {
                    subscribers[topic] = new List<ISubscriber>();
                }
                subscribers[topic].Add(subscriber);
            }
        }

        public void Unsubscribe(string topic, ISubscriber subscriber) {
            if (string.IsNullOrEmpty(topic) || subscriber == null) { 
                throw new ArgumentException("Topic or subscriber cannot be null.");
            }

            lock (lockObj) {
                if (subscribers.TryGetValue(topic, out var handlers)) {
                    handlers.Remove(subscriber);

                    if (handlers.Count == 0) {
                        subscribers.Remove(topic);
                    }
                }
            }
        }
    }
}
